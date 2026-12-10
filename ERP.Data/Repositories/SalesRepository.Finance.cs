using Dapper;
using ERP.Common.Models;
using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>Invoices, customer payments, allocations, returns / credit notes and commissions.</summary>
    public partial class SalesRepository
    {
        #region Invoices

        private const string InvoiceSelectSql = @"
            SELECT h.*, " + HeaderColumnsSql + @", so.OrderNumber, t.ReferenceNumber AS JournalReference
            FROM sales.SalesInvoices h " + HeaderJoinsSql + @"
            LEFT JOIN sales.SalesOrders so ON so.SalesOrderID = h.SalesOrderID
            LEFT JOIN Account.Transactions t ON t.TransactionID = h.TransactionID";

        public async Task<IEnumerable<SalesInvoice>> GetInvoicesAsync(SalesDocumentFilter filter)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesInvoice>(InvoiceSelectSql + @"
                    WHERE h.IsDeleted = 0
                      AND (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@SalesOrderID IS NULL OR h.SalesOrderID = @SalesOrderID)
                      AND (@Status IS NULL OR h.Status = @Status
                           OR (@Status = 'Overdue' AND h.Status IN ('Posted','PartiallyPaid') AND h.DueDate < CAST(GETDATE() AS DATE) AND h.BalanceDue > 0)
                           OR (@Status = 'Open' AND h.Status IN ('Posted','PartiallyPaid')))
                      AND (@FromDate IS NULL OR h.InvoiceDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.InvoiceDate <= @ToDate)
                      AND (@Search IS NULL OR h.InvoiceNumber LIKE @Search OR c.CustomerName LIKE @Search OR h.CustomerPONumber LIKE @Search)
                    ORDER BY h.InvoiceDate DESC, h.InvoiceID DESC", FilterParams(filter));
        }

        public async Task<SalesInvoice> GetInvoiceByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var inv = await con.QueryFirstOrDefaultAsync<SalesInvoice>(InvoiceSelectSql + " WHERE h.InvoiceID = @id AND h.IsDeleted = 0", new { id });
                if (inv == null) return null;

                inv.Lines = (await con.QueryAsync<SalesInvoiceLine>($@"
                    SELECT d.*, {LineProductColumnsSql},
                           ISNULL((SELECT SUM(rd.Quantity) FROM sales.SalesReturnDetails rd
                                   INNER JOIN sales.SalesReturns r ON r.SalesReturnID = rd.SalesReturnID
                                   WHERE rd.InvoiceDetailID = d.InvoiceDetailID AND r.Status = 'Posted'), 0) AS ReturnedQuantity
                    FROM sales.SalesInvoiceDetails d
                    INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                    WHERE d.InvoiceID = @id ORDER BY d.LineNumber", new { id })).ToList();

                inv.Allocations = (await con.QueryAsync<PaymentAllocation>(@"
                    SELECT a.*, @number AS InvoiceNumber,
                           COALESCE(p.PaymentNumber, r.ReturnNumber) AS SourceNumber,
                           CASE WHEN a.PaymentID IS NOT NULL THEN 'Payment' ELSE 'CreditNote' END AS SourceType
                    FROM sales.PaymentAllocations a
                    LEFT JOIN sales.CustomerPayments p ON p.PaymentID = a.PaymentID
                    LEFT JOIN sales.SalesReturns r ON r.SalesReturnID = a.SalesReturnID
                    WHERE a.InvoiceID = @id AND a.IsActive = 1
                    ORDER BY a.AllocationDate", new { id, number = inv.InvoiceNumber })).ToList();
                return inv;
            }
        }

        public async Task<int> SaveInvoiceAsync(SalesInvoice inv)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        if (inv.InvoiceID == 0)
                        {
                            inv.InvoiceNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.Invoice);
                            inv.InvoiceID = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO sales.SalesInvoices
                                (InvoiceNumber, InvoiceDate, DueDate, CustomerID, SalesOrderID, SalespersonID, OrganizationID, ProjectID, CustomerPONumber, BillingAddress,
                                 Status, SubTotal, LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount, PaidAmount, CreditedAmount, Notes,
                                 IsDeleted, CreatedDate, CreatedBy)
                                VALUES
                                (@InvoiceNumber, @InvoiceDate, @DueDate, @CustomerID, @SalesOrderID, @SalespersonID, @OrganizationID, @ProjectID, @CustomerPONumber, @BillingAddress,
                                 'Draft', @SubTotal, @LineDiscountAmount, @HeaderDiscountAmount, @TaxAmount, @ShippingCharge, @TotalAmount, 0, 0, @Notes,
                                 0, GETDATE(), @CreatedBy);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);", inv, tran);
                        }
                        else
                        {
                            var rows = await con.ExecuteAsync(@"
                                UPDATE sales.SalesInvoices
                                SET InvoiceDate = @InvoiceDate, DueDate = @DueDate, CustomerID = @CustomerID, SalesOrderID = @SalesOrderID,
                                    SalespersonID = @SalespersonID, OrganizationID = @OrganizationID, ProjectID = @ProjectID,
                                    CustomerPONumber = @CustomerPONumber, BillingAddress = @BillingAddress,
                                    SubTotal = @SubTotal, LineDiscountAmount = @LineDiscountAmount, HeaderDiscountAmount = @HeaderDiscountAmount,
                                    TaxAmount = @TaxAmount, ShippingCharge = @ShippingCharge, TotalAmount = @TotalAmount, Notes = @Notes,
                                    UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                                WHERE InvoiceID = @InvoiceID AND Status = 'Draft' AND IsDeleted = 0", inv, tran);
                            if (rows == 0) throw new InvalidOperationException("Only draft invoices can be edited.");
                            await con.ExecuteAsync("DELETE FROM sales.SalesInvoiceDetails WHERE InvoiceID = @InvoiceID", inv, tran);
                        }

                        foreach (var l in inv.Lines)
                        {
                            l.InvoiceID = inv.InvoiceID;
                            await con.ExecuteAsync(@"
                                INSERT INTO sales.SalesInvoiceDetails
                                (InvoiceID, LineNumber, SalesOrderDetailID, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount,
                                 TaxPercent, TaxAmount, LineTotal, RevenueAccountID)
                                VALUES (@InvoiceID, @LineNumber, @SalesOrderDetailID, @ProductID, @Description, @Quantity, @UnitPrice, @DiscountPercent, @DiscountAmount,
                                        @TaxPercent, @TaxAmount, @LineTotal, @RevenueAccountID)", l, tran);
                        }

                        tran.Commit();
                        return inv.InvoiceID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("SaveInvoice failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> DeleteDraftInvoiceAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.ExecuteAsync("UPDATE sales.SalesInvoices SET IsDeleted = 1, UpdatedDate = GETDATE() WHERE InvoiceID = @id AND Status = 'Draft'", new { id }) > 0;
        }

        /// <summary>
        /// Posts a draft invoice: status -> Posted, order lines' invoiced quantity updated (never above ordered),
        /// journal written and linked - all in one SQL transaction.
        /// </summary>
        public async Task<long> PostInvoiceAsync(int invoiceId, JournalPostingRequest journal, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var posted = (await con.QueryAsync<(int InvoiceID, int? SalesOrderID)>(@"
                            UPDATE sales.SalesInvoices
                            SET Status = 'Posted', PostedDate = GETDATE(), PostedBy = @userId, UpdatedDate = GETDATE(), UpdatedBy = @userId
                            OUTPUT inserted.InvoiceID, inserted.SalesOrderID
                            WHERE InvoiceID = @invoiceId AND Status = 'Draft' AND IsDeleted = 0;",
                            new { invoiceId, userId }, tran)).ToList();
                        if (posted.Count == 0)
                            throw new InvalidOperationException("Only a draft invoice can be posted.");
                        var soId = posted[0].SalesOrderID;

                        var lines = (await con.QueryAsync<SalesInvoiceLine>(
                            "SELECT * FROM sales.SalesInvoiceDetails WHERE InvoiceID = @invoiceId AND SalesOrderDetailID IS NOT NULL",
                            new { invoiceId }, tran)).ToList();
                        foreach (var g in lines.GroupBy(l => l.SalesOrderDetailID.Value))
                        {
                            var qty = g.Sum(x => x.Quantity);
                            var ok = await con.ExecuteAsync(@"
                                UPDATE sales.SalesOrderDetails SET InvoicedQuantity = InvoicedQuantity + @qty
                                WHERE SalesOrderDetailID = @id AND InvoicedQuantity + @qty <= Quantity",
                                new { id = g.Key, qty }, tran);
                            if (ok == 0)
                                throw new InvalidOperationException("Invoice quantity exceeds the quantity remaining to invoice on the sales order.");
                        }

                        var transactionId = await JournalWriter.InsertAsync(con, tran, journal);
                        await con.ExecuteAsync("UPDATE sales.SalesInvoices SET TransactionID = @transactionId WHERE InvoiceID = @invoiceId",
                            new { transactionId, invoiceId }, tran);

                        await RefreshOrderStatusAsync(con, tran, soId);

                        tran.Commit();
                        return transactionId;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"PostInvoice {invoiceId} failed", ex);
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Cancels a posted invoice that has no payments / credit notes applied: reverses the journal and
        /// gives the quantities back to the sales order.
        /// </summary>
        public async Task<bool> CancelInvoiceAsync(int invoiceId, string reason, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var inv = await con.QueryFirstOrDefaultAsync<SalesInvoice>(
                            "SELECT * FROM sales.SalesInvoices WITH (UPDLOCK) WHERE InvoiceID = @invoiceId AND IsDeleted = 0", new { invoiceId }, tran);
                        if (inv == null) throw new InvalidOperationException("Invoice not found.");
                        if (inv.Status != "Posted")
                            throw new InvalidOperationException(inv.Status == "Draft"
                                ? "A draft invoice is deleted, not cancelled."
                                : "Only a posted invoice without payments or credit notes can be cancelled. Cancel the payments / credit notes first.");
                        if (await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.PaymentAllocations WHERE InvoiceID = @invoiceId AND IsActive = 1", new { invoiceId }, tran) > 0
                            || await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sales.SalesReturns WHERE InvoiceID = @invoiceId AND Status = 'Posted'", new { invoiceId }, tran) > 0)
                            throw new InvalidOperationException("The invoice has payments or credit notes applied.");

                        if (inv.TransactionID.HasValue)
                            await JournalWriter.ReverseAsync(con, tran, inv.TransactionID.Value, $"Invoice {inv.InvoiceNumber} cancelled: {reason}", userId);

                        await con.ExecuteAsync(@"
                            UPDATE sod SET InvoicedQuantity = sod.InvoicedQuantity - x.Qty
                            FROM sales.SalesOrderDetails sod
                            INNER JOIN (SELECT SalesOrderDetailID, SUM(Quantity) AS Qty FROM sales.SalesInvoiceDetails
                                        WHERE InvoiceID = @invoiceId AND SalesOrderDetailID IS NOT NULL GROUP BY SalesOrderDetailID) x
                                    ON x.SalesOrderDetailID = sod.SalesOrderDetailID;
                            UPDATE sales.SalesInvoices
                            SET Status = 'Cancelled', CancelledDate = GETDATE(), CancelledBy = @userId, CancelReason = @reason, UpdatedDate = GETDATE(), UpdatedBy = @userId
                            WHERE InvoiceID = @invoiceId;
                            UPDATE sales.SalesCommissions SET Status = 'Cancelled' WHERE InvoiceID = @invoiceId AND Status IN ('Pending','Approved');",
                            new { invoiceId, userId, reason }, tran);

                        await RefreshOrderStatusAsync(con, tran, inv.SalesOrderID);
                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"CancelInvoice {invoiceId} failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<IEnumerable<InvoiceOutstanding>> GetOutstandingInvoicesAsync(int? customerId)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<InvoiceOutstanding>(@"
                    SELECT * FROM sales.vw_InvoiceOutstanding
                    WHERE (@customerId IS NULL OR CustomerID = @customerId)
                    ORDER BY DueDate, InvoiceID", new { customerId });
        }

        #endregion

        #region Allocations (shared by payments and credit notes)

        /// <summary>
        /// Applies a payment or a credit note to invoices of the same customer (inside the caller's transaction).
        /// Each allocation is limited by the invoice balance and by the unallocated amount of the source.
        /// </summary>
        private static async Task AllocateInternalAsync(IDbConnection con, IDbTransaction tran, int customerId, int? paymentId, int? returnId,
            IEnumerable<PaymentAllocation> allocations, DateTime allocationDate, Guid? userId)
        {
            foreach (var a in allocations.Where(x => x.Amount > 0).GroupBy(x => x.InvoiceID).Select(g => new { InvoiceID = g.Key, Amount = g.Sum(x => x.Amount) }))
            {
                var inv = await con.QueryFirstOrDefaultAsync<SalesInvoice>(
                    "SELECT InvoiceID, InvoiceNumber, CustomerID, Status, BalanceDue FROM sales.SalesInvoices WITH (UPDLOCK) WHERE InvoiceID = @InvoiceID AND IsDeleted = 0",
                    new { a.InvoiceID }, tran);
                if (inv == null) throw new InvalidOperationException($"Invoice {a.InvoiceID} not found.");
                if (inv.CustomerID != customerId) throw new InvalidOperationException($"Invoice {inv.InvoiceNumber} belongs to another customer.");
                if (inv.Status != "Posted" && inv.Status != "PartiallyPaid")
                    throw new InvalidOperationException($"Invoice {inv.InvoiceNumber} is {inv.Status} and can not receive allocations.");
                if (a.Amount > inv.BalanceDue)
                    throw new InvalidOperationException($"Allocation {a.Amount:N2} exceeds the balance of invoice {inv.InvoiceNumber} ({inv.BalanceDue:N2}).");

                int sourceRows;
                if (paymentId.HasValue)
                    sourceRows = await con.ExecuteAsync(@"
                        UPDATE sales.CustomerPayments SET AllocatedAmount = AllocatedAmount + @Amount
                        WHERE PaymentID = @paymentId AND Status = 'Posted' AND AllocatedAmount + @Amount <= Amount",
                        new { a.Amount, paymentId }, tran);
                else
                    sourceRows = await con.ExecuteAsync(@"
                        UPDATE sales.SalesReturns SET AllocatedAmount = AllocatedAmount + @Amount
                        WHERE SalesReturnID = @returnId AND Status = 'Posted' AND AllocatedAmount + @Amount <= TotalAmount",
                        new { a.Amount, returnId }, tran);
                if (sourceRows == 0)
                    throw new InvalidOperationException("The allocated total exceeds the unallocated amount.");

                await con.ExecuteAsync(@"
                    INSERT INTO sales.PaymentAllocations (PaymentID, SalesReturnID, InvoiceID, Amount, AllocationDate, IsActive, CreatedDate, CreatedBy)
                    VALUES (@paymentId, @returnId, @InvoiceID, @Amount, @allocationDate, 1, GETDATE(), @userId)",
                    new { paymentId, returnId, a.InvoiceID, a.Amount, allocationDate = allocationDate.Date, userId }, tran);

                await RecalculateInvoiceAsync(con, tran, a.InvoiceID, userId);
            }
        }

        /// <summary>Deactivates all allocations of a payment / credit note and recalculates the affected invoices.</summary>
        private static async Task ReleaseAllocationsAsync(IDbConnection con, IDbTransaction tran, int? paymentId, int? returnId, Guid? userId)
        {
            var invoiceIds = (await con.QueryAsync<int>(@"
                UPDATE sales.PaymentAllocations SET IsActive = 0
                OUTPUT inserted.InvoiceID
                WHERE IsActive = 1 AND ((@paymentId IS NOT NULL AND PaymentID = @paymentId) OR (@returnId IS NOT NULL AND SalesReturnID = @returnId))",
                new { paymentId, returnId }, tran)).Distinct().ToList();

            foreach (var id in invoiceIds)
                await RecalculateInvoiceAsync(con, tran, id, userId);
        }

        #endregion

        #region Payments

        private const string PaymentSelectSql = @"
            SELECT h.*, c.CustomerCode, c.CustomerName, a.AccountName AS DepositAccountName, t.ReferenceNumber AS JournalReference
            FROM sales.CustomerPayments h
            INNER JOIN sales.Customers c ON c.CustomerID = h.CustomerID
            LEFT JOIN Account.Accounts a ON a.AccountID = h.DepositAccountID
            LEFT JOIN Account.Transactions t ON t.TransactionID = h.TransactionID";

        public async Task<IEnumerable<CustomerPayment>> GetPaymentsAsync(SalesDocumentFilter filter)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<CustomerPayment>(PaymentSelectSql + @"
                    WHERE (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@Status IS NULL OR h.Status = @Status OR (@Status = 'Unallocated' AND h.Status = 'Posted' AND h.UnallocatedAmount > 0))
                      AND (@FromDate IS NULL OR h.PaymentDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.PaymentDate <= @ToDate)
                      AND (@Search IS NULL OR h.PaymentNumber LIKE @Search OR c.CustomerName LIKE @Search OR h.ReferenceNumber LIKE @Search)
                    ORDER BY h.PaymentDate DESC, h.PaymentID DESC", FilterParams(filter));
        }

        public async Task<CustomerPayment> GetPaymentByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var p = await con.QueryFirstOrDefaultAsync<CustomerPayment>(PaymentSelectSql + " WHERE h.PaymentID = @id", new { id });
                if (p != null)
                    p.Allocations = (await con.QueryAsync<PaymentAllocation>(@"
                        SELECT a.*, i.InvoiceNumber, @number AS SourceNumber, 'Payment' AS SourceType
                        FROM sales.PaymentAllocations a
                        INNER JOIN sales.SalesInvoices i ON i.InvoiceID = a.InvoiceID
                        WHERE a.PaymentID = @id AND a.IsActive = 1 ORDER BY a.AllocationID", new { id, number = p.PaymentNumber })).ToList();
                return p;
            }
        }

        public async Task<int> CreatePaymentAsync(CustomerPayment p, JournalPostingRequest journal)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        p.PaymentNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.Payment);
                        journal.ReferenceNumber = p.PaymentNumber;
                        p.TransactionID = await JournalWriter.InsertAsync(con, tran, journal);

                        p.PaymentID = await con.ExecuteScalarAsync<int>(@"
                            INSERT INTO sales.CustomerPayments
                            (PaymentNumber, PaymentDate, CustomerID, Amount, AllocatedAmount, PaymentMethod, DepositAccountID, ReferenceNumber, ChequeNumber, ChequeDate,
                             OrganizationID, ProjectID, Status, TransactionID, Notes, CreatedDate, CreatedBy)
                            VALUES
                            (@PaymentNumber, @PaymentDate, @CustomerID, @Amount, 0, @PaymentMethod, @DepositAccountID, @ReferenceNumber, @ChequeNumber, @ChequeDate,
                             @OrganizationID, @ProjectID, 'Posted', @TransactionID, @Notes, GETDATE(), @CreatedBy);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);", p, tran);

                        if (p.Allocations != null && p.Allocations.Any())
                            await AllocateInternalAsync(con, tran, p.CustomerID, p.PaymentID, null, p.Allocations, p.PaymentDate, p.CreatedBy);

                        tran.Commit();
                        return p.PaymentID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("CreatePayment failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> AllocatePaymentAsync(int paymentId, List<PaymentAllocation> allocations, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var p = await con.QueryFirstOrDefaultAsync<CustomerPayment>(
                            "SELECT * FROM sales.CustomerPayments WITH (UPDLOCK) WHERE PaymentID = @paymentId", new { paymentId }, tran);
                        if (p == null || p.Status != "Posted") throw new InvalidOperationException("Only a posted payment can be allocated.");

                        await AllocateInternalAsync(con, tran, p.CustomerID, paymentId, null, allocations, DateTime.Today, userId);
                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"AllocatePayment {paymentId} failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> CancelPaymentAsync(int paymentId, string reason, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var p = await con.QueryFirstOrDefaultAsync<CustomerPayment>(
                            "SELECT * FROM sales.CustomerPayments WITH (UPDLOCK) WHERE PaymentID = @paymentId", new { paymentId }, tran);
                        if (p == null || p.Status != "Posted") throw new InvalidOperationException("Only a posted payment can be cancelled.");

                        await ReleaseAllocationsAsync(con, tran, paymentId, null, userId);

                        if (p.TransactionID.HasValue)
                            await JournalWriter.ReverseAsync(con, tran, p.TransactionID.Value, $"Payment {p.PaymentNumber} cancelled: {reason}", userId);

                        await con.ExecuteAsync(@"
                            UPDATE sales.CustomerPayments
                            SET Status = 'Cancelled', AllocatedAmount = 0, CancelledDate = GETDATE(), CancelledBy = @userId, CancelReason = @reason
                            WHERE PaymentID = @paymentId", new { paymentId, userId, reason }, tran);

                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"CancelPayment {paymentId} failed", ex);
                        throw;
                    }
                }
            }
        }

        #endregion

        #region Returns / credit notes

        private const string ReturnSelectSql = @"
            SELECT h.*, c.CustomerCode, c.CustomerName, i.InvoiceNumber, t.ReferenceNumber AS JournalReference
            FROM sales.SalesReturns h
            INNER JOIN sales.Customers c ON c.CustomerID = h.CustomerID
            LEFT JOIN sales.SalesInvoices i ON i.InvoiceID = h.InvoiceID
            LEFT JOIN Account.Transactions t ON t.TransactionID = h.TransactionID";

        public async Task<IEnumerable<SalesReturn>> GetReturnsAsync(SalesDocumentFilter filter)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesReturn>(ReturnSelectSql + @"
                    WHERE h.IsDeleted = 0
                      AND (@CustomerID IS NULL OR h.CustomerID = @CustomerID)
                      AND (@Status IS NULL OR h.Status = @Status OR (@Status = 'Unallocated' AND h.Status = 'Posted' AND h.AllocatedAmount < h.TotalAmount))
                      AND (@FromDate IS NULL OR h.ReturnDate >= @FromDate)
                      AND (@ToDate IS NULL OR h.ReturnDate <= @ToDate)
                      AND (@Search IS NULL OR h.ReturnNumber LIKE @Search OR c.CustomerName LIKE @Search OR i.InvoiceNumber LIKE @Search)
                    ORDER BY h.ReturnDate DESC, h.SalesReturnID DESC", FilterParams(filter));
        }

        public async Task<SalesReturn> GetReturnByIdAsync(int id)
        {
            using (var con = CreateConnection())
            {
                var r = await con.QueryFirstOrDefaultAsync<SalesReturn>(ReturnSelectSql + " WHERE h.SalesReturnID = @id AND h.IsDeleted = 0", new { id });
                if (r != null)
                {
                    r.Lines = (await con.QueryAsync<SalesReturnLine>($@"
                        SELECT d.*, {LineProductColumnsSql} FROM sales.SalesReturnDetails d
                        INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                        WHERE d.SalesReturnID = @id ORDER BY d.LineNumber", new { id })).ToList();
                    r.LineDiscountAmount = r.Lines.Sum(l => l.DiscountAmount);
                }
                return r;
            }
        }

        public async Task<int> SaveReturnAsync(SalesReturn r)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        if (r.SalesReturnID == 0)
                        {
                            r.ReturnNumber = await NextNumberAsync(con, tran, SalesDocumentTypes.SalesReturn);
                            r.SalesReturnID = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO sales.SalesReturns
                                (ReturnNumber, ReturnDate, CustomerID, InvoiceID, ReturnType, Reason, OrganizationID, ProjectID, Status, SubTotal, TaxAmount, TotalAmount,
                                 AllocatedAmount, Notes, IsDeleted, CreatedDate, CreatedBy)
                                VALUES
                                (@ReturnNumber, @ReturnDate, @CustomerID, @InvoiceID, @ReturnType, @Reason, @OrganizationID, @ProjectID, 'Draft', @SubTotal, @TaxAmount, @TotalAmount,
                                 0, @Notes, 0, GETDATE(), @CreatedBy);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);", r, tran);
                        }
                        else
                        {
                            var rows = await con.ExecuteAsync(@"
                                UPDATE sales.SalesReturns
                                SET ReturnDate = @ReturnDate, CustomerID = @CustomerID, InvoiceID = @InvoiceID, ReturnType = @ReturnType, Reason = @Reason,
                                    OrganizationID = @OrganizationID, ProjectID = @ProjectID, SubTotal = @SubTotal, TaxAmount = @TaxAmount, TotalAmount = @TotalAmount,
                                    Notes = @Notes, UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                                WHERE SalesReturnID = @SalesReturnID AND Status = 'Draft' AND IsDeleted = 0", r, tran);
                            if (rows == 0) throw new InvalidOperationException("Only draft returns can be edited.");
                            await con.ExecuteAsync("DELETE FROM sales.SalesReturnDetails WHERE SalesReturnID = @SalesReturnID", r, tran);
                        }

                        foreach (var l in r.Lines)
                        {
                            l.SalesReturnID = r.SalesReturnID;
                            await con.ExecuteAsync(@"
                                INSERT INTO sales.SalesReturnDetails
                                (SalesReturnID, LineNumber, InvoiceDetailID, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TaxPercent, TaxAmount, LineTotal)
                                VALUES (@SalesReturnID, @LineNumber, @InvoiceDetailID, @ProductID, @Description, @Quantity, @UnitPrice, @DiscountPercent, @DiscountAmount, @TaxPercent, @TaxAmount, @LineTotal)", l, tran);
                        }

                        tran.Commit();
                        return r.SalesReturnID;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("SaveReturn failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> DeleteDraftReturnAsync(int id)
        {
            using (var con = CreateConnection())
                return await con.ExecuteAsync("UPDATE sales.SalesReturns SET IsDeleted = 1, UpdatedDate = GETDATE() WHERE SalesReturnID = @id AND Status = 'Draft'", new { id }) > 0;
        }

        public async Task<IEnumerable<SalesInvoiceLine>> GetReturnableInvoiceLinesAsync(int invoiceId, int? excludeReturnId)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesInvoiceLine>($@"
                    SELECT d.*, {LineProductColumnsSql},
                           ISNULL((SELECT SUM(rd.Quantity) FROM sales.SalesReturnDetails rd
                                   INNER JOIN sales.SalesReturns r ON r.SalesReturnID = rd.SalesReturnID
                                   WHERE rd.InvoiceDetailID = d.InvoiceDetailID AND r.Status = 'Posted' AND r.ReturnType = 'GoodsReturn'
                                     AND (@excludeReturnId IS NULL OR r.SalesReturnID <> @excludeReturnId)), 0) AS ReturnedQuantity
                    FROM sales.SalesInvoiceDetails d
                    INNER JOIN sales.Products p ON p.ProductID = d.ProductID
                    WHERE d.InvoiceID = @invoiceId ORDER BY d.LineNumber", new { invoiceId, excludeReturnId });
        }

        /// <summary>
        /// Posts a draft credit note: validates returned quantities against the invoice, writes the journal and
        /// applies the credit to the linked invoice (up to its balance).
        /// </summary>
        public async Task<long> PostReturnAsync(int returnId, JournalPostingRequest journal, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var r = await con.QueryFirstOrDefaultAsync<SalesReturn>(
                            "SELECT * FROM sales.SalesReturns WITH (UPDLOCK) WHERE SalesReturnID = @returnId AND IsDeleted = 0", new { returnId }, tran);
                        if (r == null || r.Status != "Draft") throw new InvalidOperationException("Only a draft return can be posted.");

                        if (r.InvoiceID.HasValue && r.ReturnType == "GoodsReturn")
                        {
                            // returned (posted) + this return <= invoiced, per invoice line
                            var over = await con.ExecuteScalarAsync<int>(@"
                                SELECT COUNT(*) FROM (
                                    SELECT rd.InvoiceDetailID, SUM(rd.Quantity) AS Qty
                                    FROM sales.SalesReturnDetails rd WHERE rd.SalesReturnID = @returnId AND rd.InvoiceDetailID IS NOT NULL
                                    GROUP BY rd.InvoiceDetailID) x
                                INNER JOIN sales.SalesInvoiceDetails d WITH (UPDLOCK) ON d.InvoiceDetailID = x.InvoiceDetailID
                                WHERE x.Qty + ISNULL((SELECT SUM(rd2.Quantity) FROM sales.SalesReturnDetails rd2
                                                      INNER JOIN sales.SalesReturns r2 ON r2.SalesReturnID = rd2.SalesReturnID
                                                      WHERE rd2.InvoiceDetailID = x.InvoiceDetailID AND r2.Status = 'Posted' AND r2.ReturnType = 'GoodsReturn'), 0) > d.Quantity",
                                new { returnId }, tran);
                            if (over > 0) throw new InvalidOperationException("Returned quantity exceeds the invoiced quantity for at least one line.");
                        }

                        var transactionId = await JournalWriter.InsertAsync(con, tran, journal);
                        await con.ExecuteAsync(@"
                            UPDATE sales.SalesReturns SET Status = 'Posted', TransactionID = @transactionId, PostedDate = GETDATE(), PostedBy = @userId,
                                   UpdatedDate = GETDATE(), UpdatedBy = @userId
                            WHERE SalesReturnID = @returnId", new { transactionId, returnId, userId }, tran);

                        // Apply to the original invoice when it still has a balance
                        if (r.InvoiceID.HasValue)
                        {
                            var balance = await con.ExecuteScalarAsync<decimal?>(
                                "SELECT BalanceDue FROM sales.SalesInvoices WHERE InvoiceID = @InvoiceID AND Status IN ('Posted','PartiallyPaid')", new { r.InvoiceID }, tran);
                            var amount = Math.Min(balance ?? 0, r.TotalAmount);
                            if (amount > 0)
                                await AllocateInternalAsync(con, tran, r.CustomerID, null, returnId,
                                    new[] { new PaymentAllocation { InvoiceID = r.InvoiceID.Value, Amount = amount } }, r.ReturnDate, userId);
                            else
                                await RecalculateInvoiceAsync(con, tran, r.InvoiceID.Value, userId); // refresh commission base
                        }

                        tran.Commit();
                        return transactionId;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"PostReturn {returnId} failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> CancelReturnAsync(int returnId, string reason, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var r = await con.QueryFirstOrDefaultAsync<SalesReturn>(
                            "SELECT * FROM sales.SalesReturns WITH (UPDLOCK) WHERE SalesReturnID = @returnId AND IsDeleted = 0", new { returnId }, tran);
                        if (r == null || r.Status != "Posted") throw new InvalidOperationException("Only a posted credit note can be cancelled.");

                        await ReleaseAllocationsAsync(con, tran, null, returnId, userId);

                        if (r.TransactionID.HasValue)
                            await JournalWriter.ReverseAsync(con, tran, r.TransactionID.Value, $"Credit note {r.ReturnNumber} cancelled: {reason}", userId);

                        await con.ExecuteAsync(@"
                            UPDATE sales.SalesReturns SET Status = 'Cancelled', AllocatedAmount = 0, CancelledDate = GETDATE(), CancelledBy = @userId,
                                   Notes = LEFT(ISNULL(Notes, '') + ' | Cancelled: ' + ISNULL(@reason, ''), 500)
                            WHERE SalesReturnID = @returnId", new { returnId, userId, reason }, tran);

                        if (r.InvoiceID.HasValue)
                            await RecalculateInvoiceAsync(con, tran, r.InvoiceID.Value, userId);

                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"CancelReturn {returnId} failed", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<bool> AllocateCreditNoteAsync(int returnId, List<PaymentAllocation> allocations, Guid? userId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var r = await con.QueryFirstOrDefaultAsync<SalesReturn>(
                            "SELECT * FROM sales.SalesReturns WITH (UPDLOCK) WHERE SalesReturnID = @returnId AND IsDeleted = 0", new { returnId }, tran);
                        if (r == null || r.Status != "Posted") throw new InvalidOperationException("Only a posted credit note can be allocated.");

                        await AllocateInternalAsync(con, tran, r.CustomerID, null, returnId, allocations, DateTime.Today, userId);
                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"AllocateCreditNote {returnId} failed", ex);
                        throw;
                    }
                }
            }
        }

        #endregion

        #region Commissions

        public async Task<IEnumerable<SalesCommission>> GetCommissionsAsync(int? salespersonId, string status, DateTime? fromDate, DateTime? toDate)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<SalesCommission>(@"
                    SELECT sc.*, sp.EmployeeID, ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS SalespersonName,
                           i.InvoiceNumber, i.InvoiceDate, c.CustomerName, pp.Name AS PeriodName
                    FROM sales.SalesCommissions sc
                    INNER JOIN sales.Salespersons sp ON sp.SalespersonID = sc.SalespersonID
                    INNER JOIN hr.Employees e ON e.EmployeeID = sp.EmployeeID
                    INNER JOIN sales.SalesInvoices i ON i.InvoiceID = sc.InvoiceID
                    INNER JOIN sales.Customers c ON c.CustomerID = i.CustomerID
                    LEFT JOIN payroll.PayrollPeriods pp ON pp.PeriodId = sc.PayrollPeriodID
                    WHERE (@salespersonId IS NULL OR sc.SalespersonID = @salespersonId)
                      AND (@status IS NULL OR sc.Status = @status)
                      AND (@fromDate IS NULL OR i.InvoiceDate >= @fromDate)
                      AND (@toDate IS NULL OR i.InvoiceDate <= @toDate)
                    ORDER BY i.InvoiceDate DESC",
                    new { salespersonId, status = string.IsNullOrWhiteSpace(status) ? null : status, fromDate, toDate });
        }

        public async Task<int> ApproveCommissionsAsync(IEnumerable<int> commissionIds, Guid? userId)
        {
            var ids = commissionIds?.ToList() ?? new List<int>();
            if (!ids.Any()) return 0;
            using (var con = CreateConnection())
                return await con.ExecuteAsync(@"
                    UPDATE sales.SalesCommissions SET Status = 'Approved', ApprovedBy = @userId, ApprovedOn = GETDATE()
                    WHERE CommissionID IN @ids AND Status = 'Pending'", new { ids, userId });
        }

        /// <summary>
        /// Pays approved commissions through payroll: one payroll.BonusEntries row (BonusType 'Commission', approved)
        /// per commission in the selected period. The payroll then posts the expense when it is approved.
        /// </summary>
        public async Task<int> TransferCommissionsToPayrollAsync(IEnumerable<int> commissionIds, int payrollPeriodId, Guid? userId)
        {
            var ids = commissionIds?.ToList() ?? new List<int>();
            if (!ids.Any()) return 0;

            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var period = await con.QueryFirstOrDefaultAsync<PayrollPeriod>(
                            "SELECT * FROM payroll.PayrollPeriods WHERE PeriodId = @payrollPeriodId", new { payrollPeriodId }, tran);
                        if (period == null) throw new InvalidOperationException("Payroll period not found.");
                        if (period.IsLocked || (period.Status != "Draft" && period.Status != "Generated"))
                            throw new InvalidOperationException($"Payroll period '{period.Name}' is {period.Status}{(period.IsLocked ? " (locked)" : "")}; commissions can only be added to an open period.");

                        var items = (await con.QueryAsync<SalesCommission>(@"
                            SELECT sc.*, sp.EmployeeID, i.InvoiceNumber
                            FROM sales.SalesCommissions sc WITH (UPDLOCK)
                            INNER JOIN sales.Salespersons sp ON sp.SalespersonID = sc.SalespersonID
                            INNER JOIN sales.SalesInvoices i ON i.InvoiceID = sc.InvoiceID
                            WHERE sc.CommissionID IN @ids AND sc.Status = 'Approved'", new { ids }, tran)).ToList();

                        foreach (var c in items)
                        {
                            var bonusId = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO payroll.BonusEntries (EmployeeId, PeriodId, BonusType, Amount, Description, IsApproved, ApprovedBy, ApprovedOn, CreatedDate, CreatedBy)
                                VALUES (@EmployeeID, @payrollPeriodId, 'Commission', @CommissionAmount, @description, 1, @userId, GETDATE(), GETDATE(), @userId);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);",
                                new { c.EmployeeID, payrollPeriodId, c.CommissionAmount, description = $"Sales commission {c.CommissionPercent:0.##}% on {c.InvoiceNumber}", userId }, tran);

                            await con.ExecuteAsync(@"
                                UPDATE sales.SalesCommissions SET Status = 'Transferred', BonusEntryID = @bonusId, PayrollPeriodID = @payrollPeriodId
                                WHERE CommissionID = @CommissionID", new { bonusId, payrollPeriodId, c.CommissionID }, tran);
                        }

                        tran.Commit();
                        return items.Count;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error("TransferCommissionsToPayroll failed", ex);
                        throw;
                    }
                }
            }
        }

        #endregion
    }
}
