using Dapper;
using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>Quotations, sales orders and deliveries.</summary>
    public partial class SalesRepository
    {
        private const string HeaderJoinsSql = @"
            INNER JOIN sales.Customers c ON c.CustomerID = h.CustomerID
            LEFT JOIN sales.Salespersons sp ON sp.SalespersonID = h.SalespersonID
            LEFT JOIN hr.Employees e ON e.EmployeeID = sp.EmployeeID
            LEFT JOIN Account.Organizations o ON o.OrganizationID = h.OrganizationID
            LEFT JOIN Account.Projects pr ON pr.ProjectID = h.ProjectID";

        private const string HeaderColumnsSql = @"
            c.CustomerCode, c.CustomerName, ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS SalespersonName,
            o.Name AS OrganizationName, pr.Name AS ProjectName";

        private const string LineProductColumnsSql = "p.ProductCode, p.ProductName, p.UnitOfMeasure";

        private static object FilterParams(SalesDocumentFilter f)
        {
            f = f ?? new SalesDocumentFilter();
            return new
            {
                f.CustomerID,
                f.SalesOrderID,
                Status = string.IsNullOrWhiteSpace(f.Status) ? null : f.Status,
                FromDate = f.FromDate?.Date,
                ToDate = f.ToDate?.Date,
                Search = string.IsNullOrWhiteSpace(f.Search) ? null : "%" + f.Search.Trim() + "%"
            };
        }

        #region Quotations

        public async Task<IEnumerable<SalesQuotation>> GetQuotationsAsync(SalesDocumentFilter filter)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesQuotation>($@"
                    SELECT h.*, {HeaderColumnsSql}, so.OrderNumber AS ConvertedOrderNumber
                    FROM sales.SalesQuotations h {HeaderJoinsSql}
                    LEFT JOIN sales.SalesOrders so ON so.SalesOrderID = h.ConvertedOrderID
                    WHERE h.IsDeleted = 0
                      AND (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@Status IS NULL OR h.Status = @Status)
                      AND (@FromDate IS NULL OR h.QuotationDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.QuotationDate <= @ToDate)
                      AND (@Search IS NULL OR h.QuotationNumber LIKE @Search OR c.CustomerName LIKE @Search)
                    ORDER BY h.QuotationDate DESC, h.QuotationID DESC", FilterParams(filter));
        }

        public async Task<SalesQuotation> GetQuotationByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var q = await con.QueryFirstOrDefaultAsync<SalesQuotation>($@"
                    SELECT h.*, {HeaderColumnsSql}, so.OrderNumber AS ConvertedOrderNumber
                    FROM sales.SalesQuotations h {HeaderJoinsSql}
                    LEFT JOIN sales.SalesOrders so ON so.SalesOrderID = h.ConvertedOrderID
                    WHERE h.QuotationID = @id AND h.IsDeleted = 0", new { id });
                if (q != null)
                    q.Lines = (await con.QueryAsync<SalesQuotationLine>($@"
                        SELECT d.*, {LineProductColumnsSql} FROM sales.SalesQuotationDetails d
                        INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                        WHERE d.QuotationID = @id ORDER BY d.LineNumber", new { id })).ToList();
                return q;
            }
        }

        public async Task<int> SaveQuotationAsync(SalesQuotation q)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        if (q.QuotationID == 0)
                        {
                            q.QuotationNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.Quotation);
                            q.QuotationID = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO sales.SalesQuotations
                                (QuotationNumber, QuotationDate, ValidUntil, CustomerID, SalespersonID, OrganizationID, ProjectID, Status,
                                 SubTotal, LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount, Notes, Terms, IsDeleted, CreatedDate, CreatedBy)
                                VALUES
                                (@QuotationNumber, @QuotationDate, @ValidUntil, @CustomerID, @SalespersonID, @OrganizationID, @ProjectID, 'Draft',
                                 @SubTotal, @LineDiscountAmount, @HeaderDiscountAmount, @TaxAmount, @ShippingCharge, @TotalAmount, @Notes, @Terms, 0, GETDATE(), @CreatedBy);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);", q, tran);
                        }
                        else
                        {
                            var rows = await con.ExecuteAsync(@"
                                UPDATE sales.SalesQuotations
                                SET QuotationDate = @QuotationDate, ValidUntil = @ValidUntil, CustomerID = @CustomerID, SalespersonID = @SalespersonID,
                                    OrganizationID = @OrganizationID, ProjectID = @ProjectID, SubTotal = @SubTotal, LineDiscountAmount = @LineDiscountAmount,
                                    HeaderDiscountAmount = @HeaderDiscountAmount, TaxAmount = @TaxAmount, ShippingCharge = @ShippingCharge,
                                    TotalAmount = @TotalAmount, Notes = @Notes, Terms = @Terms, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                                WHERE QuotationID = @QuotationID AND Status = 'Draft' AND IsDeleted = 0", q, tran);
                            if (rows == 0) throw new InvalidOperationException("Only draft quotations can be edited.");
                            await con.ExecuteAsync("DELETE FROM sales.SalesQuotationDetails WHERE QuotationID = @QuotationID", q, tran);
                        }

                        foreach (var l in q.Lines)
                        {
                            l.QuotationID = q.QuotationID;
                            await con.ExecuteAsync(@"
                                INSERT INTO sales.SalesQuotationDetails
                                (QuotationID, LineNumber, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TaxPercent, TaxAmount, LineTotal)
                                VALUES (@QuotationID, @LineNumber, @ProductID, @Description, @Quantity, @UnitPrice, @DiscountPercent, @DiscountAmount, @TaxPercent, @TaxAmount, @LineTotal)", l, tran);
                        }

                        tran.Commit();
                        return q.QuotationID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("SaveQuotation failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> SetQuotationStatusAsync(int id, string newStatus, string[] fromStatuses, Guid? userId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteAsync(@"
                    UPDATE sales.SalesQuotations SET Status = @newStatus, UpdatedDate = GETDATE(), UpdatedBy = @userId
                    WHERE QuotationID = @id AND IsDeleted = 0 AND Status IN @fromStatuses",
                    new { id, newStatus, fromStatuses, userId }) > 0;
        }

        public async Task<int> ConvertQuotationToOrderAsync(int quotationId, SalesOrder order)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var locked = await con.ExecuteAsync(@"
                            UPDATE sales.SalesQuotations SET UpdatedDate = GETDATE()
                            WHERE QuotationID = @quotationId AND Status IN ('Draft','Sent','Accepted') AND ConvertedOrderID IS NULL AND IsDeleted = 0",
                            new { quotationId }, tran);
                        if (locked == 0)
                            throw new InvalidOperationException("Only an open (draft / sent / accepted) quotation can be converted.");

                        var orderId = await InsertOrderAsync(con, tran, order);

                        await con.ExecuteAsync(@"
                            UPDATE sales.SalesQuotations SET Status = 'Converted', ConvertedOrderID = @orderId, UpdatedBy = @userId
                            WHERE QuotationID = @quotationId", new { quotationId, orderId, userId = order.CreatedBy }, tran);

                        tran.Commit();
                        return orderId;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Convert quotation {quotationId} failed", ex);
                        throw;
                    }
                }
            }
        }

        #endregion

        #region Orders

        private const string OrderFulfilmentColumnsSql = @"
            CASE WHEN NOT EXISTS (SELECT 1 FROM sales.SalesOrderDetails d WHERE d.SalesOrderID = h.SalesOrderID AND d.DeliveredQuantity > 0) THEN 'NotDelivered'
                 WHEN NOT EXISTS (SELECT 1 FROM sales.SalesOrderDetails d INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                                  WHERE d.SalesOrderID = h.SalesOrderID AND p.ProductType = 'Goods' AND d.DeliveredQuantity < d.Quantity) THEN 'Delivered'
                 ELSE 'Partial' END AS DeliveryStatus,
            CASE WHEN NOT EXISTS (SELECT 1 FROM sales.SalesOrderDetails d WHERE d.SalesOrderID = h.SalesOrderID AND d.InvoicedQuantity > 0) THEN 'NotInvoiced'
                 WHEN NOT EXISTS (SELECT 1 FROM sales.SalesOrderDetails d WHERE d.SalesOrderID = h.SalesOrderID AND d.InvoicedQuantity < d.Quantity) THEN 'Invoiced'
                 ELSE 'Partial' END AS InvoiceStatus";

        public async Task<IEnumerable<SalesOrder>> GetOrdersAsync(SalesDocumentFilter filter)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesOrder>($@"
                    SELECT h.*, {HeaderColumnsSql}, q.QuotationNumber, {OrderFulfilmentColumnsSql}
                    FROM sales.SalesOrders h {HeaderJoinsSql}
                    LEFT JOIN sales.SalesQuotations q ON q.QuotationID = h.QuotationID
                    WHERE h.IsDeleted = 0
                      AND (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@Status IS NULL OR h.Status = @Status)
                      AND (@FromDate IS NULL OR h.OrderDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.OrderDate <= @ToDate)
                      AND (@Search IS NULL OR h.OrderNumber LIKE @Search OR c.CustomerName LIKE @Search OR h.CustomerPONumber LIKE @Search)
                    ORDER BY h.OrderDate DESC, h.SalesOrderID DESC", FilterParams(filter));
        }

        public async Task<SalesOrder> GetOrderByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var o = await con.QueryFirstOrDefaultAsync<SalesOrder>($@"
                    SELECT h.*, {HeaderColumnsSql}, q.QuotationNumber, {OrderFulfilmentColumnsSql}
                    FROM sales.SalesOrders h {HeaderJoinsSql}
                    LEFT JOIN sales.SalesQuotations q ON q.QuotationID = h.QuotationID
                    WHERE h.SalesOrderID = @id AND h.IsDeleted = 0", new { id });
                if (o != null)
                    o.Lines = (await con.QueryAsync<SalesOrderLine>($@"
                        SELECT d.*, {LineProductColumnsSql} FROM sales.SalesOrderDetails d
                        INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                        WHERE d.SalesOrderID = @id ORDER BY d.LineNumber", new { id })).ToList();
                return o;
            }
        }

        private static async Task<int> InsertOrderAsync(IDbConnection con, IDbTransaction tran, SalesOrder o)
        {
            o.OrderNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.SalesOrder);
            o.SalesOrderID = await con.ExecuteScalarAsync<int>(@"
                INSERT INTO sales.SalesOrders
                (OrderNumber, OrderDate, ExpectedDeliveryDate, CustomerID, QuotationID, SalespersonID, OrganizationID, ProjectID, CustomerPONumber,
                 ShippingAddressID, Status, SubTotal, LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount, Notes, IsDeleted, CreatedDate, CreatedBy)
                VALUES
                (@OrderNumber, @OrderDate, @ExpectedDeliveryDate, @CustomerID, @QuotationID, @SalespersonID, @OrganizationID, @ProjectID, @CustomerPONumber,
                 @ShippingAddressID, 'Draft', @SubTotal, @LineDiscountAmount, @HeaderDiscountAmount, @TaxAmount, @ShippingCharge, @TotalAmount, @Notes, 0, GETDATE(), @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() AS INT);", o, tran);
            await InsertOrderLinesAsync(con, tran, o);
            return o.SalesOrderID;
        }

        private static async Task InsertOrderLinesAsync(IDbConnection con, IDbTransaction tran, SalesOrder o)
        {
            foreach (var l in o.Lines)
            {
                l.SalesOrderID = o.SalesOrderID;
                await con.ExecuteAsync(@"
                    INSERT INTO sales.SalesOrderDetails
                    (SalesOrderID, LineNumber, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TaxPercent, TaxAmount, LineTotal, DeliveredQuantity, InvoicedQuantity)
                    VALUES (@SalesOrderID, @LineNumber, @ProductID, @Description, @Quantity, @UnitPrice, @DiscountPercent, @DiscountAmount, @TaxPercent, @TaxAmount, @LineTotal, 0, 0)", l, tran);
            }
        }

        public async Task<int> SaveOrderAsync(SalesOrder o)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        if (o.SalesOrderID == 0)
                        {
                            await InsertOrderAsync(con, tran, o);
                        }
                        else
                        {
                            var rows = await con.ExecuteAsync(@"
                                UPDATE sales.SalesOrders
                                SET OrderDate = @OrderDate, ExpectedDeliveryDate = @ExpectedDeliveryDate, CustomerID = @CustomerID, SalespersonID = @SalespersonID,
                                    OrganizationID = @OrganizationID, ProjectID = @ProjectID, CustomerPONumber = @CustomerPONumber, ShippingAddressID = @ShippingAddressID,
                                    SubTotal = @SubTotal, LineDiscountAmount = @LineDiscountAmount, HeaderDiscountAmount = @HeaderDiscountAmount, TaxAmount = @TaxAmount,
                                    ShippingCharge = @ShippingCharge, TotalAmount = @TotalAmount, Notes = @Notes, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                                WHERE SalesOrderID = @SalesOrderID AND Status = 'Draft' AND IsDeleted = 0", o, tran);
                            if (rows == 0) throw new InvalidOperationException("Only draft sales orders can be edited.");
                            await con.ExecuteAsync("DELETE FROM sales.SalesOrderDetails WHERE SalesOrderID = @SalesOrderID", o, tran);
                            await InsertOrderLinesAsync(con, tran, o);
                        }
                        tran.Commit();
                        return o.SalesOrderID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("SaveOrder failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> SetOrderStatusAsync(int id, string newStatus, string[] fromStatuses, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                // An order with deliveries or invoices can not be cancelled
                var guard = newStatus == "Cancelled"
                    ? " AND NOT EXISTS (SELECT 1 FROM sales.SalesOrderDetails d WHERE d.SalesOrderID = @id AND (d.DeliveredQuantity > 0 OR d.InvoicedQuantity > 0))"
                    : "";
                return await con.ExecuteAsync(@"
                    UPDATE sales.SalesOrders
                    SET Status = @newStatus, UpdatedDate = GETDATE(), UpdatedBy = @userId,
                        ConfirmedDate = CASE WHEN @newStatus = 'Confirmed' AND ConfirmedDate IS NULL THEN GETDATE() ELSE ConfirmedDate END,
                        ConfirmedBy   = CASE WHEN @newStatus = 'Confirmed' AND ConfirmedBy IS NULL THEN @userId ELSE ConfirmedBy END
                    WHERE SalesOrderID = @id AND IsDeleted = 0 AND Status IN @fromStatuses" + guard,
                    new { id, newStatus, fromStatuses, userId }) > 0;
            }
        }

        #endregion

        #region Deliveries

        public async Task<IEnumerable<Delivery>> GetDeliveriesAsync(SalesDocumentFilter filter, int? salesOrderId)
        {
            var f = filter ?? new SalesDocumentFilter();
            using (var con = CreateConnection())
                return await con.QueryAsync<Delivery>(@"
                    SELECT h.*, so.OrderNumber, c.CustomerCode, c.CustomerName,
                           (SELECT SUM(Quantity) FROM sales.DeliveryDetails d WHERE d.DeliveryID = h.DeliveryID) AS TotalQuantity
                    FROM sales.Deliveries h
                    INNER JOIN sales.SalesOrders so ON so.SalesOrderID = h.SalesOrderID
                    INNER JOIN sales.Customers c ON c.CustomerID = h.CustomerID
                    WHERE (@salesOrderId IS NULL OR h.SalesOrderID = @salesOrderId)
                      AND (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@Status IS NULL OR h.Status = @Status)
                      AND (@FromDate IS NULL OR h.DeliveryDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.DeliveryDate <= @ToDate)
                      AND (@Search IS NULL OR h.DeliveryNumber LIKE @Search OR so.OrderNumber LIKE @Search OR c.CustomerName LIKE @Search)
                    ORDER BY h.DeliveryDate DESC, h.DeliveryID DESC",
                    new
                    {
                        salesOrderId,
                        f.CustomerID,
                        Status = string.IsNullOrWhiteSpace(f.Status) ? null : f.Status,
                        FromDate = f.FromDate?.Date,
                        ToDate = f.ToDate?.Date,
                        Search = string.IsNullOrWhiteSpace(f.Search) ? null : "%" + f.Search.Trim() + "%"
                    });
        }

        public async Task<Delivery> GetDeliveryByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var d = await con.QueryFirstOrDefaultAsync<Delivery>(@"
                    SELECT h.*, so.OrderNumber, c.CustomerCode, c.CustomerName
                    FROM sales.Deliveries h
                    INNER JOIN sales.SalesOrders so ON so.SalesOrderID = h.SalesOrderID
                    INNER JOIN sales.Customers c ON c.CustomerID = h.CustomerID
                    WHERE h.DeliveryID = @id", new { id });
                if (d != null)
                    d.Lines = (await con.QueryAsync<DeliveryLine>(@"
                        SELECT dd.*, p.ProductCode, p.ProductName, p.UnitOfMeasure, sod.Quantity AS OrderedQuantity
                        FROM sales.DeliveryDetails dd
                        INNER JOIN sales.Products p ON p.ProductID = dd.ProductID
                        INNER JOIN sales.SalesOrderDetails sod ON sod.SalesOrderDetailID = dd.SalesOrderDetailID
                        WHERE dd.DeliveryID = @id", new { id })).ToList();
                return d;
            }
        }

        public async Task<int> CreateDeliveryAsync(Delivery d)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var order = await con.QueryFirstOrDefaultAsync<SalesOrder>(
                            "SELECT * FROM sales.SalesOrders WITH (UPDLOCK) WHERE SalesOrderID = @SalesOrderID AND IsDeleted = 0", d, tran);
                        if (order == null) throw new InvalidOperationException("Sales order not found.");
                        if (order.Status != "Confirmed") throw new InvalidOperationException("Deliveries can only be created for confirmed sales orders.");

                        d.CustomerID = order.CustomerID;
                        d.DeliveryNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.Delivery);
                        d.DeliveryID = await con.ExecuteScalarAsync<int>(@"
                            INSERT INTO sales.Deliveries (DeliveryNumber, DeliveryDate, SalesOrderID, CustomerID, ShippingAddress, CarrierName, VehicleNumber, TrackingNumber, Status, Notes, CreatedDate, CreatedBy)
                            VALUES (@DeliveryNumber, @DeliveryDate, @SalesOrderID, @CustomerID, @ShippingAddress, @CarrierName, @VehicleNumber, @TrackingNumber, 'Delivered', @Notes, GETDATE(), @CreatedBy);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);", d, tran);

                        foreach (var l in d.Lines.Where(x => x.Quantity > 0))
                        {
                            var productId = await con.QueryFirstOrDefaultAsync<int?>(@"
                                UPDATE sales.SalesOrderDetails
                                SET DeliveredQuantity = DeliveredQuantity + @Quantity
                                OUTPUT inserted.ProductID
                                WHERE SalesOrderDetailID = @SalesOrderDetailID AND SalesOrderID = @SalesOrderID
                                  AND DeliveredQuantity + @Quantity <= Quantity",
                                new { l.Quantity, l.SalesOrderDetailID, d.SalesOrderID }, tran);
                            if (!productId.HasValue)
                                throw new InvalidOperationException("A delivery quantity exceeds the quantity remaining on the order line.");

                            l.DeliveryID = d.DeliveryID;
                            l.ProductID = productId.Value;
                            await con.ExecuteAsync(@"
                                INSERT INTO sales.DeliveryDetails (DeliveryID, SalesOrderDetailID, ProductID, Quantity)
                                VALUES (@DeliveryID, @SalesOrderDetailID, @ProductID, @Quantity)", l, tran);
                        }

                        await RefreshOrderStatusAsync(con, tran, d.SalesOrderID);
                        tran.Commit();
                        return d.DeliveryID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("CreateDelivery failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> CancelDeliveryAsync(int id, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var soId = await con.QueryFirstOrDefaultAsync<int?>(@"
                            UPDATE sales.Deliveries SET Status = 'Cancelled', UpdatedDate = GETDATE(), UpdatedBy = @userId
                            OUTPUT inserted.SalesOrderID
                            WHERE DeliveryID = @id AND Status = 'Delivered'", new { id, userId }, tran);
                        if (!soId.HasValue) { tran.Rollback(); return false; }

                        await con.ExecuteAsync(@"
                            UPDATE sod SET DeliveredQuantity = sod.DeliveredQuantity - dd.Quantity
                            FROM sales.SalesOrderDetails sod
                            INNER JOIN sales.DeliveryDetails dd ON dd.SalesOrderDetailID = sod.SalesOrderDetailID
                            WHERE dd.DeliveryID = @id", new { id }, tran);

                        await RefreshOrderStatusAsync(con, tran, soId);
                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"CancelDelivery {id} failed", ex);
                        throw;
                    }
                }
            }
        }

        #endregion
    }
}
