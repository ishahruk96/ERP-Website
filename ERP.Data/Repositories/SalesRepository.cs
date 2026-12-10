using Dapper;
using ERP.Common.Models.Sales;
using log4net;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>
    /// Sales module data access (schema [sales]).
    /// Split into partial files: masters (this file), documents (quotation/order/delivery),
    /// finance (invoice/payment/return/commission) and reports.
    /// Every operation that changes balances or posts to accounting runs in one SQL transaction.
    /// </summary>
    public partial class SalesRepository : ISalesRepository
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(SalesRepository));

        private SqlConnection CreateConnection()
        {
            return new SqlConnection(ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString);
        }

        #region Helpers

        /// <summary>Allocates the next document number (row-locked, inside the caller's transaction).</summary>
        private static async Task<string> NextNumberAsync(IDbConnection con, IDbTransaction tran, string documentType)
        {
            var number = await con.ExecuteScalarAsync<string>(@"
                DECLARE @n INT, @p NVARCHAR(10), @pad INT;
                UPDATE sales.DocumentSequences WITH (UPDLOCK, ROWLOCK)
                SET @n = NextNumber, @p = Prefix, @pad = PadLength, NextNumber = NextNumber + 1
                WHERE DocumentType = @documentType;
                IF @n IS NULL
                BEGIN
                    INSERT INTO sales.DocumentSequences(DocumentType, Prefix, NextNumber, PadLength) VALUES (@documentType, UPPER(LEFT(@documentType, 3)) + '-', 2, 6);
                    SELECT @n = 1, @p = UPPER(LEFT(@documentType, 3)) + '-', @pad = 6;
                END
                SELECT @p + CASE WHEN LEN(CAST(@n AS NVARCHAR(20))) >= @pad THEN CAST(@n AS NVARCHAR(20))
                                 ELSE RIGHT(REPLICATE('0', @pad) + CAST(@n AS NVARCHAR(20)), @pad) END;",
                new { documentType }, tran);
            return number;
        }

        /// <summary>
        /// Recalculates paid / credited amounts and status of an invoice from its active allocations
        /// and maintains the salesperson commission (earned when the invoice is fully paid).
        /// </summary>
        private static Task RecalculateInvoiceAsync(IDbConnection con, IDbTransaction tran, int invoiceId, Guid? userId)
        {
            return con.ExecuteAsync(@"
                UPDATE i
                SET PaidAmount = x.Paid,
                    CreditedAmount = x.Credited,
                    Status = CASE WHEN i.Status IN ('Draft','Cancelled') THEN i.Status
                                  WHEN i.TotalAmount - x.Paid - x.Credited <= 0 THEN 'Paid'
                                  WHEN x.Paid + x.Credited > 0 THEN 'PartiallyPaid'
                                  ELSE 'Posted' END,
                    UpdatedDate = GETDATE()
                FROM sales.SalesInvoices i
                CROSS APPLY (
                    SELECT ISNULL(SUM(CASE WHEN a.PaymentID IS NOT NULL THEN a.Amount END), 0) AS Paid,
                           ISNULL(SUM(CASE WHEN a.SalesReturnID IS NOT NULL THEN a.Amount END), 0) AS Credited
                    FROM sales.PaymentAllocations a
                    WHERE a.InvoiceID = i.InvoiceID AND a.IsActive = 1
                ) x
                WHERE i.InvoiceID = @invoiceId;

                DECLARE @status NVARCHAR(20), @spId INT, @base DECIMAL(18,2), @pct DECIMAL(5,2);
                SELECT @status = i.Status, @spId = i.SalespersonID,
                       @base = (i.TotalAmount - i.TaxAmount - i.ShippingCharge)
                               - ISNULL((SELECT SUM(r.TotalAmount - r.TaxAmount) FROM sales.SalesReturns r
                                         WHERE r.InvoiceID = i.InvoiceID AND r.Status = 'Posted'), 0)
                FROM sales.SalesInvoices i WHERE i.InvoiceID = @invoiceId;
                SELECT @pct = CommissionPercent FROM sales.Salespersons WHERE SalespersonID = @spId AND IsActive = 1;

                IF @status = 'Paid' AND @spId IS NOT NULL AND ISNULL(@pct, 0) > 0 AND @base > 0
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sales.SalesCommissions WHERE InvoiceID = @invoiceId)
                        INSERT INTO sales.SalesCommissions (SalespersonID, InvoiceID, BaseAmount, CommissionPercent, CommissionAmount, Status, CreatedDate, CreatedBy)
                        VALUES (@spId, @invoiceId, @base, @pct, ROUND(@base * @pct / 100, 2), 'Pending', GETDATE(), @userId);
                    ELSE
                        UPDATE sales.SalesCommissions
                        SET Status = 'Pending', BaseAmount = @base, CommissionPercent = @pct, CommissionAmount = ROUND(@base * @pct / 100, 2)
                        WHERE InvoiceID = @invoiceId AND Status = 'Cancelled';
                END
                ELSE
                    UPDATE sales.SalesCommissions SET Status = 'Cancelled'
                    WHERE InvoiceID = @invoiceId AND Status IN ('Pending', 'Approved');",
                new { invoiceId, userId }, tran);
        }

        /// <summary>Closes a confirmed order when every line is invoiced and every goods line is delivered; reopens it otherwise.</summary>
        private static Task RefreshOrderStatusAsync(IDbConnection con, IDbTransaction tran, int? salesOrderId)
        {
            if (!salesOrderId.HasValue) return Task.CompletedTask;
            return con.ExecuteAsync(@"
                DECLARE @open BIT = CASE WHEN EXISTS (
                    SELECT 1 FROM sales.SalesOrderDetails d
                    INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                    WHERE d.SalesOrderID = @salesOrderId
                      AND (d.InvoicedQuantity < d.Quantity OR (p.ProductType = 'Goods' AND d.DeliveredQuantity < d.Quantity))) THEN 1 ELSE 0 END;
                UPDATE sales.SalesOrders
                SET Status = CASE WHEN @open = 1 THEN 'Confirmed' ELSE 'Closed' END, UpdatedDate = GETDATE()
                WHERE SalesOrderID = @salesOrderId AND Status IN ('Confirmed', 'Closed');",
                new { salesOrderId }, tran);
        }

        #endregion

        #region Customer groups

        public async Task<IEnumerable<CustomerGroup>> GetCustomerGroupsAsync(bool activeOnly)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<CustomerGroup>(@"
                    SELECT g.*, (SELECT COUNT(*) FROM sales.Customers c WHERE c.CustomerGroupID = g.CustomerGroupID AND c.IsDeleted = 0) AS CustomerCount
                    FROM sales.CustomerGroups g
                    WHERE (@activeOnly = 0 OR g.IsActive = 1)
                    ORDER BY g.GroupName", new { activeOnly });
        }

        public async Task<CustomerGroup> GetCustomerGroupByIdAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<CustomerGroup>("SELECT * FROM sales.CustomerGroups WHERE CustomerGroupID = @id", new { id });
        }

        public async Task<int> SaveCustomerGroupAsync(CustomerGroup g)
        {
            using (var con = CreateConnection())
            {
                if (g.CustomerGroupID == 0)
                    return await con.ExecuteScalarAsync<int>(@"
                        INSERT INTO sales.CustomerGroups (GroupName, Description, DefaultDiscountPercent, DefaultPaymentTermDays, IsActive, CreatedDate, CreatedBy)
                        VALUES (@GroupName, @Description, @DefaultDiscountPercent, @DefaultPaymentTermDays, @IsActive, GETDATE(), @CreatedBy);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);", g);

                await con.ExecuteAsync(@"
                    UPDATE sales.CustomerGroups
                    SET GroupName = @GroupName, Description = @Description, DefaultDiscountPercent = @DefaultDiscountPercent,
                        DefaultPaymentTermDays = @DefaultPaymentTermDays, IsActive = @IsActive, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                    WHERE CustomerGroupID = @CustomerGroupID", g);
                return g.CustomerGroupID;
            }
        }

        public async Task<(bool Success, string Message)> DeleteCustomerGroupAsync(int id)
        {
            using (var con = CreateConnection())
            {
                if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.Customers WHERE CustomerGroupID = @id AND IsDeleted = 0", new { id }) > 0)
                    return (false, "The group has customers. Move them to another group first.");
                if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.SalesPrices WHERE CustomerGroupID = @id", new { id }) > 0)
                {
                    await con.ExecuteAsync("UPDATE sales.CustomerGroups SET IsActive = 0 WHERE CustomerGroupID = @id", new { id });
                    return (true, "The group is used by price rules and was deactivated.");
                }
                var rows = await con.ExecuteAsync("DELETE FROM sales.CustomerGroups WHERE CustomerGroupID = @id", new { id });
                return rows > 0 ? (true, "Customer group deleted.") : (false, "Customer group not found.");
            }
        }

        #endregion

        #region Customers

        private const string CustomerSelectSql = @"
            SELECT c.*, g.GroupName, ISNULL(g.DefaultDiscountPercent, 0) AS GroupDiscountPercent,
                   ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS SalespersonName,
                   a.AccountName AS ReceivableAccountName,
                   ISNULL(b.Balance, 0) AS Balance
            FROM sales.Customers c
            LEFT JOIN sales.CustomerGroups g ON g.CustomerGroupID = c.CustomerGroupID
            LEFT JOIN sales.Salespersons sp ON sp.SalespersonID = c.SalespersonID
            LEFT JOIN hr.Employees e ON e.EmployeeID = sp.EmployeeID
            LEFT JOIN Account.Accounts a ON a.AccountID = c.ReceivableAccountID
            LEFT JOIN sales.vw_CustomerBalances b ON b.CustomerID = c.CustomerID";

        public async Task<IEnumerable<Customer>> GetCustomersAsync(string search, int? groupId, bool activeOnly)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<Customer>(CustomerSelectSql + @"
                    WHERE c.IsDeleted = 0
                      AND (@activeOnly = 0 OR c.IsActive = 1)
                      AND (@groupId IS NULL OR c.CustomerGroupID = @groupId)
                      AND (@search IS NULL OR c.CustomerName LIKE @search OR c.CustomerCode LIKE @search OR c.Phone LIKE @search OR c.Email LIKE @search)
                    ORDER BY c.CustomerName",
                    new { activeOnly, groupId, search = string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim() + "%" });
        }

        public async Task<Customer> GetCustomerByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var customer = await con.QueryFirstOrDefaultAsync<Customer>(CustomerSelectSql + " WHERE c.CustomerID = @id AND c.IsDeleted = 0", new { id });
                if (customer != null)
                    customer.Addresses = (await con.QueryAsync<CustomerAddress>(
                        "SELECT * FROM sales.CustomerAddresses WHERE CustomerID = @id ORDER BY AddressType, IsDefault DESC, AddressID", new { id })).ToList();
                return customer;
            }
        }

        public async Task<bool> CustomerCodeExistsAsync(string code, int excludeId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.Customers WHERE CustomerCode = @code AND CustomerID <> @excludeId", new { code, excludeId }) > 0;
        }

        public async Task<int> SaveCustomerAsync(Customer c)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        if (c.CustomerID == 0)
                        {
                            if (string.IsNullOrWhiteSpace(c.CustomerCode))
                                c.CustomerCode = await NextNumberAsync(con, tran, SalesDocumentTypes.Customer);

                            c.CustomerID = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO sales.Customers
                                (CustomerCode, CustomerName, CustomerGroupID, ContactPerson, Email, Phone, Mobile, TaxNumber, CreditLimit, PaymentTermDays,
                                 OpeningBalance, OpeningBalanceDate, ReceivableAccountID, SalespersonID, OrganizationID, Notes, IsActive, IsDeleted, CreatedDate, CreatedBy)
                                VALUES
                                (@CustomerCode, @CustomerName, @CustomerGroupID, @ContactPerson, @Email, @Phone, @Mobile, @TaxNumber, @CreditLimit, @PaymentTermDays,
                                 @OpeningBalance, @OpeningBalanceDate, @ReceivableAccountID, @SalespersonID, @OrganizationID, @Notes, @IsActive, 0, GETDATE(), @CreatedBy);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);", c, tran);
                        }
                        else
                        {
                            await con.ExecuteAsync(@"
                                UPDATE sales.Customers
                                SET CustomerCode = @CustomerCode, CustomerName = @CustomerName, CustomerGroupID = @CustomerGroupID, ContactPerson = @ContactPerson,
                                    Email = @Email, Phone = @Phone, Mobile = @Mobile, TaxNumber = @TaxNumber, CreditLimit = @CreditLimit,
                                    PaymentTermDays = @PaymentTermDays, OpeningBalance = @OpeningBalance, OpeningBalanceDate = @OpeningBalanceDate,
                                    ReceivableAccountID = @ReceivableAccountID, SalespersonID = @SalespersonID, OrganizationID = @OrganizationID,
                                    Notes = @Notes, IsActive = @IsActive, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                                WHERE CustomerID = @CustomerID AND IsDeleted = 0", c, tran);
                        }

                        // Addresses: update existing, insert new, remove the ones no longer present (unless used by an order)
                        var keepIds = c.Addresses.Where(a => a.AddressID > 0).Select(a => a.AddressID).ToList();
                        await con.ExecuteAsync(@"
                            DELETE FROM sales.CustomerAddresses
                            WHERE CustomerID = @CustomerID
                              AND (@hasKeep = 0 OR AddressID NOT IN @keepIds)
                              AND NOT EXISTS (SELECT 1 FROM sales.SalesOrders o WHERE o.ShippingAddressID = sales.CustomerAddresses.AddressID)",
                            new { c.CustomerID, hasKeep = keepIds.Any() ? 1 : 0, keepIds = keepIds.Any() ? keepIds : new List<int> { 0 } }, tran);

                        foreach (var a in c.Addresses.Where(a => !string.IsNullOrWhiteSpace(a.AddressLine1)))
                        {
                            a.CustomerID = c.CustomerID;
                            if (a.AddressID > 0)
                                await con.ExecuteAsync(@"
                                    UPDATE sales.CustomerAddresses
                                    SET AddressType = @AddressType, AddressLine1 = @AddressLine1, AddressLine2 = @AddressLine2, City = @City,
                                        State = @State, PostalCode = @PostalCode, Country = @Country, IsDefault = @IsDefault
                                    WHERE AddressID = @AddressID AND CustomerID = @CustomerID", a, tran);
                            else
                                await con.ExecuteAsync(@"
                                    INSERT INTO sales.CustomerAddresses (CustomerID, AddressType, AddressLine1, AddressLine2, City, State, PostalCode, Country, IsDefault)
                                    VALUES (@CustomerID, @AddressType, @AddressLine1, @AddressLine2, @City, @State, @PostalCode, @Country, @IsDefault)", a, tran);
                        }

                        tran.Commit();
                        return c.CustomerID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"SaveCustomer failed ({c.CustomerCode})", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<(bool Success, string Message)> DeleteCustomerAsync(int id, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                var hasOpenItems = await con.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM sales.SalesInvoices WHERE CustomerID = @id AND Status IN ('Draft','Posted','PartiallyPaid')", new { id });
                if (hasOpenItems > 0)
                    return (false, "The customer has open invoices and can not be deleted.");

                var rows = await con.ExecuteAsync(@"
                    UPDATE sales.Customers SET IsDeleted = 1, IsActive = 0, UpdatedDate = GETDATE(), UpdatedBy = @userId
                    WHERE CustomerID = @id AND IsDeleted = 0", new { id, userId });
                return rows > 0 ? (true, "Customer deleted.") : (false, "Customer not found.");
            }
        }

        public async Task<decimal> GetCustomerBalanceAsync(int customerId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<decimal>("SELECT ISNULL(SUM(Debit - Credit), 0) FROM sales.vw_CustomerLedger WHERE CustomerID = @customerId", new { customerId });
        }

        #endregion

        #region Products

        private const string ProductSelectSql = @"
            SELECT p.*, a.AccountName AS RevenueAccountName
            FROM sales.Products p
            LEFT JOIN Account.Accounts a ON a.AccountID = p.RevenueAccountID";

        public async Task<IEnumerable<Product>> GetProductsAsync(string search, bool activeOnly)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<Product>(ProductSelectSql + @"
                    WHERE p.IsDeleted = 0 AND (@activeOnly = 0 OR p.IsActive = 1)
                      AND (@search IS NULL OR p.ProductName LIKE @search OR p.ProductCode LIKE @search)
                    ORDER BY p.ProductName",
                    new { activeOnly, search = string.IsNullOrWhiteSpace(search) ? null : "%" + search.Trim() + "%" });
        }

        public async Task<Product> GetProductByIdAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<Product>(ProductSelectSql + " WHERE p.ProductID = @id AND p.IsDeleted = 0", new { id });
        }

        public async Task<IEnumerable<Product>> GetProductsByIdsAsync(IEnumerable<int> ids)
        {
            var list = ids?.Distinct().ToList() ?? new List<int>();
            if (!list.Any()) return new List<Product>();
            using (var con = CreateConnection())
                return await con.QueryAsync<Product>(ProductSelectSql + " WHERE p.ProductID IN @list", new { list });
        }

        public async Task<bool> ProductCodeExistsAsync(string code, int excludeId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.Products WHERE ProductCode = @code AND ProductID <> @excludeId", new { code, excludeId }) > 0;
        }

        public async Task<int> SaveProductAsync(Product p)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    if (p.ProductID == 0)
                    {
                        if (string.IsNullOrWhiteSpace(p.ProductCode))
                            p.ProductCode = await NextNumberAsync(con, tran, SalesDocumentTypes.Product);
                        p.ProductID = await con.ExecuteScalarAsync<int>(@"
                            INSERT INTO sales.Products (ProductCode, ProductName, Description, ProductType, UnitOfMeasure, UnitPrice, TaxPercent, RevenueAccountID, IsActive, IsDeleted, CreatedDate, CreatedBy)
                            VALUES (@ProductCode, @ProductName, @Description, @ProductType, @UnitOfMeasure, @UnitPrice, @TaxPercent, @RevenueAccountID, @IsActive, 0, GETDATE(), @CreatedBy);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);", p, tran);
                    }
                    else
                    {
                        await con.ExecuteAsync(@"
                            UPDATE sales.Products
                            SET ProductCode = @ProductCode, ProductName = @ProductName, Description = @Description, ProductType = @ProductType,
                                UnitOfMeasure = @UnitOfMeasure, UnitPrice = @UnitPrice, TaxPercent = @TaxPercent, RevenueAccountID = @RevenueAccountID,
                                IsActive = @IsActive, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                            WHERE ProductID = @ProductID AND IsDeleted = 0", p, tran);
                    }
                    tran.Commit();
                    return p.ProductID;
                }
            }
        }

        public async Task<(bool Success, string Message)> DeleteProductAsync(int id, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                var rows = await con.ExecuteAsync(@"
                    UPDATE sales.Products SET IsDeleted = 1, IsActive = 0, UpdatedDate = GETDATE(), UpdatedBy = @userId
                    WHERE ProductID = @id AND IsDeleted = 0", new { id, userId });
                return rows > 0 ? (true, "Product deleted.") : (false, "Product not found.");
            }
        }

        #endregion

        #region Price rules

        public async Task<IEnumerable<SalesPrice>> GetSalesPricesAsync(int? productId)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesPrice>(@"
                    SELECT sp.*, p.ProductCode, p.ProductName, g.GroupName, c.CustomerName
                    FROM sales.SalesPrices sp
                    INNER JOIN sales.Products p ON p.ProductID = sp.ProductID
                    LEFT JOIN sales.CustomerGroups g ON g.CustomerGroupID = sp.CustomerGroupID
                    LEFT JOIN sales.Customers c ON c.CustomerID = sp.CustomerID
                    WHERE (@productId IS NULL OR sp.ProductID = @productId)
                    ORDER BY p.ProductName, sp.EffectiveFrom DESC, sp.MinQuantity", new { productId });
        }

        public async Task<int> SaveSalesPriceAsync(SalesPrice sp)
        {
            using (var con = CreateConnection())
            {
                if (sp.SalesPriceID == 0)
                    return await con.ExecuteScalarAsync<int>(@"
                        INSERT INTO sales.SalesPrices (ProductID, CustomerGroupID, CustomerID, MinQuantity, UnitPrice, DiscountPercent, EffectiveFrom, EffectiveTo, IsActive, CreatedDate, CreatedBy)
                        VALUES (@ProductID, @CustomerGroupID, @CustomerID, @MinQuantity, @UnitPrice, @DiscountPercent, @EffectiveFrom, @EffectiveTo, @IsActive, GETDATE(), @CreatedBy);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);", sp);

                await con.ExecuteAsync(@"
                    UPDATE sales.SalesPrices
                    SET ProductID = @ProductID, CustomerGroupID = @CustomerGroupID, CustomerID = @CustomerID, MinQuantity = @MinQuantity,
                        UnitPrice = @UnitPrice, DiscountPercent = @DiscountPercent, EffectiveFrom = @EffectiveFrom, EffectiveTo = @EffectiveTo, IsActive = @IsActive
                    WHERE SalesPriceID = @SalesPriceID", sp);
                return sp.SalesPriceID;
            }
        }

        public async Task<bool> DeleteSalesPriceAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.ExecuteAsync("DELETE FROM sales.SalesPrices WHERE SalesPriceID = @id", new { id }) > 0;
        }

        public async Task<IEnumerable<SalesPrice>> GetApplicablePriceRulesAsync(int productId, int? customerId, int? customerGroupId, decimal quantity, DateTime date)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesPrice>(@"
                    SELECT * FROM sales.SalesPrices
                    WHERE ProductID = @productId AND IsActive = 1
                      AND EffectiveFrom <= @date AND (EffectiveTo IS NULL OR EffectiveTo >= @date)
                      AND MinQuantity <= @quantity
                      AND ((CustomerID IS NULL AND CustomerGroupID IS NULL)
                           OR (@customerId IS NOT NULL AND CustomerID = @customerId)
                           OR (@customerGroupId IS NOT NULL AND CustomerGroupID = @customerGroupId))",
                    new { productId, customerId, customerGroupId, quantity, date = date.Date });
        }

        #endregion

        #region Salespersons

        private const string SalespersonSelectSql = @"
            SELECT sp.*, e.EmployeeCode, ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS EmployeeName, e.Email, e.Phone,
                   ISNULL((SELECT SUM(i.TotalAmount - i.TaxAmount - i.ShippingCharge) FROM sales.SalesInvoices i
                           WHERE i.SalespersonID = sp.SalespersonID AND i.Status IN ('Posted','PartiallyPaid','Paid')
                             AND i.InvoiceDate >= DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1)), 0) AS CurrentMonthSales
            FROM sales.Salespersons sp
            INNER JOIN hr.Employees e ON e.EmployeeID = sp.EmployeeID";

        public async Task<IEnumerable<Salesperson>> GetSalespersonsAsync(bool activeOnly)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<Salesperson>(SalespersonSelectSql + " WHERE (@activeOnly = 0 OR sp.IsActive = 1) ORDER BY e.FirstName", new { activeOnly });
        }

        public async Task<Salesperson> GetSalespersonByIdAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<Salesperson>(SalespersonSelectSql + " WHERE sp.SalespersonID = @id", new { id });
        }

        public async Task<int> SaveSalespersonAsync(Salesperson s)
        {
            using (var con = CreateConnection())
            {
                if (s.SalespersonID == 0)
                {
                    var existing = await con.QueryFirstOrDefaultAsync<int?>("SELECT SalespersonID FROM sales.Salespersons WHERE EmployeeID = @EmployeeID", s);
                    if (existing.HasValue)
                        throw new InvalidOperationException("This employee is already a salesperson.");
                    return await con.ExecuteScalarAsync<int>(@"
                        INSERT INTO sales.Salespersons (EmployeeID, CommissionPercent, MonthlyTarget, IsActive, CreatedDate, CreatedBy)
                        VALUES (@EmployeeID, @CommissionPercent, @MonthlyTarget, @IsActive, GETDATE(), @CreatedBy);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);", s);
                }
                await con.ExecuteAsync(@"
                    UPDATE sales.Salespersons
                    SET CommissionPercent = @CommissionPercent, MonthlyTarget = @MonthlyTarget, IsActive = @IsActive, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                    WHERE SalespersonID = @SalespersonID", s);
                return s.SalespersonID;
            }
        }

        #endregion
    }
}
