using Dapper;
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>
    /// Salary payment cycle: workflow transitions, approval posting, partial / bulk payments, payment
    /// cancellation, loan ledger and the payroll / HR / accounting salary reports.
    /// Every operation that changes money is done in ONE SQL transaction together with its journal.
    /// </summary>
    public partial class PayrollRepository
    {
        private const string InsertTrailSql = @"
            INSERT INTO [payroll].[PayrollAuditTrail] (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
            VALUES (@PayrollId, @Action, @FromStatus, @ToStatus, @PerformedBy, @PerformedOn, @Remarks)";

        #region Workflow

        /// <summary>
        /// Moves a payroll from one of <paramref name="fromStatuses"/> to <paramref name="toStatus"/> (unposted payrolls only)
        /// and records who did it. Returns false when the payroll is not in an expected status any more.
        /// </summary>
        public async Task<bool> TransitionPayrollStatusAsync(int payrollId, string[] fromStatuses, string toStatus, Guid userId, string remarks)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    var current = await con.QueryFirstOrDefaultAsync<string>(
                        "SELECT Status FROM [payroll].[Payrolls] WITH (UPDLOCK) WHERE PayrollId = @payrollId AND TransactionId IS NULL",
                        new { payrollId }, tran);
                    if (current == null || !fromStatuses.Contains(current))
                    {
                        tran.Rollback();
                        return false;
                    }

                    await con.ExecuteAsync(@"
                        UPDATE [payroll].[Payrolls]
                        SET Status = @toStatus,
                            SubmittedBy = CASE WHEN @toStatus = 'PendingReview' THEN @userId ELSE SubmittedBy END,
                            SubmittedOn = CASE WHEN @toStatus = 'PendingReview' THEN GETDATE() ELSE SubmittedOn END,
                            ReviewedBy  = CASE WHEN @toStatus = 'PendingApproval' THEN @userId WHEN @toStatus = 'PendingReview' THEN NULL ELSE ReviewedBy END,
                            ReviewedOn  = CASE WHEN @toStatus = 'PendingApproval' THEN GETDATE() WHEN @toStatus = 'PendingReview' THEN NULL ELSE ReviewedOn END,
                            RejectedBy  = CASE WHEN @toStatus = 'Rejected' THEN @userId ELSE RejectedBy END,
                            RejectedOn  = CASE WHEN @toStatus = 'Rejected' THEN GETDATE() ELSE RejectedOn END,
                            RejectionReason = CASE WHEN @toStatus = 'Rejected' THEN @remarks ELSE RejectionReason END,
                            UpdatedDate = GETDATE(), UpdatedBy = @userId
                        WHERE PayrollId = @payrollId",
                        new { payrollId, toStatus, userId, remarks = Cut(remarks, 500) }, tran);

                    await con.ExecuteAsync(InsertTrailSql, new PayrollAuditTrail
                    {
                        PayrollId = payrollId,
                        Action = toStatus,
                        FromStatus = current,
                        ToStatus = toStatus,
                        PerformedBy = userId,
                        PerformedOn = DateTime.Now,
                        Remarks = Cut(remarks, 500)
                    }, tran);

                    tran.Commit();
                    return true;
                }
            }
        }

        /// <summary>
        /// Approves a payroll that is pending approval, posts its accrual journal and records one loan
        /// installment per loan (unique per loan + payroll, so it can never be deducted twice) in ONE transaction.
        /// </summary>
        public async Task<long> ApprovePayrollWithJournalAsync(int payrollId, Guid approverId, JournalPostingRequest journal,
            IEnumerable<KeyValuePair<int, decimal>> loanRecoveries, PayrollAuditTrail audit)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var rows = await con.ExecuteAsync(@"
                            UPDATE [payroll].[Payrolls]
                            SET Status = 'Approved', ApprovedBy = @approverId, ApprovedOn = GETDATE(),
                                UpdatedDate = GETDATE(), UpdatedBy = @approverId
                            WHERE PayrollId = @payrollId AND Status = 'PendingApproval' AND TransactionId IS NULL",
                            new { payrollId, approverId }, tran);
                        if (rows == 0)
                            throw new InvalidOperationException("Only a payroll that is pending approval can be approved.");

                        var transactionId = await JournalWriter.InsertAsync(con, tran, journal);
                        await con.ExecuteAsync("UPDATE [payroll].[Payrolls] SET TransactionId = @transactionId WHERE PayrollId = @payrollId",
                            new { transactionId, payrollId }, tran);

                        foreach (var loan in loanRecoveries ?? Enumerable.Empty<KeyValuePair<int, decimal>>())
                        {
                            var balance = await con.QueryFirstOrDefaultAsync<decimal?>(
                                "SELECT RemainingBalance FROM [payroll].[EmployeeLoans] WITH (UPDLOCK) WHERE LoanId = @LoanId AND Status = 'Active'",
                                new { LoanId = loan.Key }, tran);
                            if (!balance.HasValue)
                                throw new InvalidOperationException($"Loan {loan.Key} is no longer active. Regenerate the payroll.");

                            var amount = Math.Min(loan.Value, balance.Value);
                            if (amount <= 0) continue;
                            var after = balance.Value - amount;

                            await con.ExecuteAsync(@"
                                INSERT INTO [payroll].[LoanTransactions]
                                    (LoanId, PayrollId, TransactionType, Amount, TransactionDate, BalanceAfter, AccountingTransactionId, Remarks, CreatedDate, CreatedBy)
                                VALUES (@LoanId, @payrollId, 'Installment', @amount, @date, @after, @transactionId, @remarks, GETDATE(), @approverId);
                                UPDATE [payroll].[EmployeeLoans]
                                SET RemainingBalance = @after,
                                    Status = CASE WHEN @after <= 0 THEN 'Closed' ELSE Status END,
                                    UpdatedDate = GETDATE(), UpdatedBy = @approverId
                                WHERE LoanId = @LoanId;",
                                new { LoanId = loan.Key, payrollId, amount, date = journal.TransactionDate, after, transactionId, remarks = Cut("Payroll " + journal.ReferenceNumber, 300), approverId }, tran);
                        }

                        audit.PerformedOn = DateTime.Now;
                        await con.ExecuteAsync(InsertTrailSql, audit, tran);

                        tran.Commit();
                        return transactionId;
                    }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
                    {
                        tran.Rollback();
                        throw new InvalidOperationException("A loan installment for this payroll was already recorded.", ex);
                    }
                    catch
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        #endregion

        #region Payments

        /// <summary>
        /// Records one or more salary payments (each with its own journal Dr Salary Payable / Cr Cash-Bank) in ONE
        /// transaction. Each payroll row is locked and the amount is checked against the remaining amount inside the
        /// transaction, so double-clicks or two users paying at the same time can never overpay.
        /// Payroll status becomes PartiallyPaid or Paid.
        /// </summary>
        public async Task<List<int>> AddSalaryPaymentsWithJournalAsync(IList<SalaryPaymentPosting> postings)
        {
            var ids = new List<int>();
            if (postings == null || postings.Count == 0) return ids;

            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        var periods = new HashSet<int>();
                        foreach (var p in postings)
                        {
                            var payment = p.Payment;
                            var row = await con.QueryFirstOrDefaultAsync<Payroll>(
                                "SELECT PayrollId, PeriodId, Status, NetSalary, PaidAmount FROM [payroll].[Payrolls] WITH (UPDLOCK, HOLDLOCK) WHERE PayrollId = @PayrollId",
                                new { payment.PayrollId }, tran);
                            if (row == null)
                                throw new InvalidOperationException($"Payroll {payment.PayrollId} not found.");
                            if (row.Status != PayrollStatuses.Approved && row.Status != PayrollStatuses.PartiallyPaid)
                                throw new InvalidOperationException($"Payroll {payment.PayrollId} is '{PayrollStatuses.Label(row.Status)}'. Only approved, unpaid payrolls can be paid.");
                            var remaining = row.NetSalary - row.PaidAmount;
                            if (payment.Amount <= 0)
                                throw new InvalidOperationException("Payment amount must be greater than zero.");
                            if (payment.Amount > remaining)
                                throw new InvalidOperationException($"Payment {payment.Amount:N2} for payroll {payment.PayrollId} exceeds the remaining amount {remaining:N2}.");

                            payment.TransactionId = await JournalWriter.InsertAsync(con, tran, p.Journal);
                            payment.Status = "Paid";
                            payment.CreatedDate = DateTime.Now;

                            var paymentId = await con.ExecuteScalarAsync<int>(@"
                                INSERT INTO [payroll].[SalaryPayments]
                                (PayrollId, PaymentMethod, PaymentDate, PaymentReference, Amount, Status, TransactionId, ApprovedBy, ApprovedOn,
                                 CreatedDate, CreatedBy, PaymentAccountID, BatchReference)
                                VALUES (@PayrollId, @PaymentMethod, @PaymentDate, @PaymentReference, @Amount, @Status, @TransactionId, @CreatedBy, GETDATE(),
                                        @CreatedDate, @CreatedBy, @PaymentAccountID, @BatchReference);
                                SELECT CAST(SCOPE_IDENTITY() AS INT);", payment, tran);

                            var paid = row.PaidAmount + payment.Amount;
                            var newStatus = paid >= row.NetSalary ? PayrollStatuses.Paid : PayrollStatuses.PartiallyPaid;
                            await con.ExecuteAsync(@"
                                UPDATE [payroll].[Payrolls] SET PaidAmount = @paid, Status = @newStatus, UpdatedDate = GETDATE(), UpdatedBy = @CreatedBy
                                WHERE PayrollId = @PayrollId",
                                new { paid, newStatus, payment.CreatedBy, payment.PayrollId }, tran);

                            p.Audit.PayrollId = payment.PayrollId;
                            p.Audit.FromStatus = row.Status;
                            p.Audit.ToStatus = newStatus;
                            p.Audit.PerformedOn = DateTime.Now;
                            await con.ExecuteAsync(InsertTrailSql, p.Audit, tran);

                            periods.Add(row.PeriodId);
                            ids.Add(paymentId);
                        }

                        foreach (var periodId in periods)
                            await RefreshPeriodPaidStatusAsync(con, tran, periodId);

                        tran.Commit();
                        return ids;
                    }
                    catch
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Cancels a salary payment: posts the reversal of its journal, marks the payment Cancelled and reduces the
        /// payroll's paid amount (status back to Approved / PartiallyPaid). The original payment row is kept.
        /// </summary>
        public async Task<SalaryPayment> CancelSalaryPaymentAsync(int paymentId, string reason, Guid userId, DateTime reversalDate)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        var payment = await con.QueryFirstOrDefaultAsync<SalaryPayment>(
                            "SELECT * FROM [payroll].[SalaryPayments] WITH (UPDLOCK) WHERE PaymentId = @paymentId", new { paymentId }, tran);
                        if (payment == null)
                            throw new InvalidOperationException("Payment not found.");
                        if (payment.Status != "Paid")
                            throw new InvalidOperationException($"Payment is '{payment.Status}' and can not be cancelled.");

                        var payroll = await con.QueryFirstOrDefaultAsync<Payroll>(
                            "SELECT PayrollId, PeriodId, Status, NetSalary, PaidAmount FROM [payroll].[Payrolls] WITH (UPDLOCK) WHERE PayrollId = @PayrollId",
                            new { payment.PayrollId }, tran);

                        if (payment.TransactionId.HasValue)
                            await JournalWriter.ReverseAsync(con, tran, payment.TransactionId.Value, "Salary payment cancelled: " + reason, userId, reversalDate);

                        await con.ExecuteAsync(@"
                            UPDATE [payroll].[SalaryPayments]
                            SET Status = 'Cancelled', CancelledBy = @userId, CancelledOn = GETDATE(), CancelReason = @reason,
                                UpdatedDate = GETDATE(), UpdatedBy = @userId
                            WHERE PaymentId = @paymentId", new { paymentId, userId, reason = Cut(reason, 300) }, tran);

                        var paid = Math.Max(0, payroll.PaidAmount - payment.Amount);
                        var newStatus = paid <= 0 ? PayrollStatuses.Approved : PayrollStatuses.PartiallyPaid;
                        await con.ExecuteAsync(@"
                            UPDATE [payroll].[Payrolls] SET PaidAmount = @paid, Status = @newStatus, UpdatedDate = GETDATE(), UpdatedBy = @userId
                            WHERE PayrollId = @PayrollId", new { paid, newStatus, userId, payroll.PayrollId }, tran);

                        await con.ExecuteAsync(InsertTrailSql, new PayrollAuditTrail
                        {
                            PayrollId = payroll.PayrollId,
                            Action = "PaymentCancelled",
                            FromStatus = payroll.Status,
                            ToStatus = newStatus,
                            PerformedBy = userId,
                            PerformedOn = DateTime.Now,
                            Remarks = Cut($"Payment #{paymentId} ({payment.Amount:N2}) cancelled: {reason}", 500)
                        }, tran);

                        await RefreshPeriodPaidStatusAsync(con, tran, payroll.PeriodId);
                        tran.Commit();
                        payment.Status = "Cancelled";
                        return payment;
                    }
                    catch
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        /// <summary>Period becomes 'Paid' when every payroll in it is paid, and goes back to 'Generated' otherwise.</summary>
        private static Task RefreshPeriodPaidStatusAsync(IDbConnection con, IDbTransaction tran, int periodId)
        {
            return con.ExecuteAsync(@"
                IF NOT EXISTS (SELECT 1 FROM [payroll].[Payrolls] WHERE PeriodId = @periodId AND Status <> 'Paid')
                   AND EXISTS (SELECT 1 FROM [payroll].[Payrolls] WHERE PeriodId = @periodId)
                    UPDATE [payroll].[PayrollPeriods] SET Status = 'Paid', UpdatedDate = GETDATE() WHERE PeriodId = @periodId AND Status <> 'Paid';
                ELSE
                    UPDATE [payroll].[PayrollPeriods] SET Status = 'Generated', UpdatedDate = GETDATE() WHERE PeriodId = @periodId AND Status = 'Paid';",
                new { periodId }, tran);
        }

        private const string PaymentRowSelect = @"
            SELECT sp.PaymentId, sp.PayrollId, p.EmployeeId, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))) AS EmployeeName,
                   pp.Name AS PeriodName, sp.PaymentDate, sp.Amount, sp.PaymentMethod, sp.PaymentReference, sp.Status,
                   sp.PaymentAccountID, a.AccountCode + ' - ' + a.AccountName AS PaymentAccountName,
                   sp.TransactionId, t.ReferenceNumber AS JournalReference, sp.BatchReference, sp.CancelledOn, sp.CancelReason, sp.CreatedDate
            FROM [payroll].[SalaryPayments] sp
            INNER JOIN [payroll].[Payrolls] p ON p.PayrollId = sp.PayrollId
            INNER JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
            INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
            LEFT JOIN [Account].[Accounts] a ON a.AccountID = sp.PaymentAccountID
            LEFT JOIN [Account].[Transactions] t ON t.TransactionID = sp.TransactionId";

        public async Task<IEnumerable<SalaryPaymentRow>> GetSalaryPaymentRowsAsync(int? payrollId, int? employeeId, int? periodId,
            DateTime? fromDate, DateTime? toDate, string status = null)
        {
            var sql = PaymentRowSelect + @"
                WHERE (@payrollId IS NULL OR sp.PayrollId = @payrollId)
                  AND (@employeeId IS NULL OR p.EmployeeId = @employeeId)
                  AND (@periodId IS NULL OR p.PeriodId = @periodId)
                  AND (@fromDate IS NULL OR sp.PaymentDate >= @fromDate)
                  AND (@toDate IS NULL OR sp.PaymentDate <= @toDate)
                  AND (@status IS NULL OR sp.Status = @status)
                ORDER BY sp.PaymentDate DESC, sp.PaymentId DESC";
            using (var con = CreateConnection())
                return await con.QueryAsync<SalaryPaymentRow>(sql, new { payrollId, employeeId, periodId, fromDate, toDate, status });
        }

        #endregion

        #region Status / reports

        public async Task<IEnumerable<PayrollPaymentStatusRow>> GetPaymentStatusRowsAsync(PayrollStatusFilter f)
        {
            f = f ?? new PayrollStatusFilter();
            const string sql = @"
                SELECT p.PayrollId, p.PeriodId, pp.Name AS PeriodName, pp.StartDate AS PeriodStart, pp.EndDate AS PeriodEnd,
                       p.EmployeeId, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))) AS EmployeeName, d.DepartmentName,
                       p.GrossSalary, p.TotalDeduction, p.NetSalary, p.PaidAmount, p.Status,
                       pay.LastPaymentDate, pay.LastPaymentMethod, ISNULL(pay.PaymentCount, 0) AS PaymentCount
                FROM [payroll].[Payrolls] p
                INNER JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
                INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                LEFT JOIN [hr].[Departments] d ON d.DepartmentID = e.DepartmentID
                OUTER APPLY (SELECT TOP 1 sp.PaymentDate AS LastPaymentDate, sp.PaymentMethod AS LastPaymentMethod,
                                    COUNT(*) OVER () AS PaymentCount
                             FROM [payroll].[SalaryPayments] sp WHERE sp.PayrollId = p.PayrollId AND sp.Status = 'Paid'
                             ORDER BY sp.PaymentDate DESC, sp.PaymentId DESC) pay
                WHERE (@PeriodId IS NULL OR p.PeriodId = @PeriodId)
                  AND (@EmployeeId IS NULL OR p.EmployeeId = @EmployeeId)
                  AND (@DepartmentId IS NULL OR e.DepartmentID = @DepartmentId)
                  AND (@FromDate IS NULL OR pp.EndDate >= @FromDate)
                  AND (@ToDate IS NULL OR pp.StartDate <= @ToDate)
                  AND (@Status IS NULL OR p.Status = @Status
                       OR (@Status = 'Unpaid' AND p.Status IN ('Approved', 'PartiallyPaid')))
                ORDER BY pp.StartDate DESC, e.FirstName, e.LastName";
            using (var con = CreateConnection())
                return await con.QueryAsync<PayrollPaymentStatusRow>(sql, new
                {
                    f.PeriodId, f.EmployeeId, f.DepartmentId, f.FromDate, f.ToDate,
                    Status = string.IsNullOrWhiteSpace(f.Status) ? null : f.Status
                });
        }

        /// <summary>Payroll totals grouped by Department, Period or Status.</summary>
        public async Task<IEnumerable<PayrollReportRow>> GetPayrollSummaryReportAsync(string groupBy, int? periodId, DateTime? fromDate, DateTime? toDate)
        {
            string key, name;
            switch (groupBy)
            {
                case "Period": key = "CAST(pp.PeriodId AS NVARCHAR(20))"; name = "pp.Name"; break;
                case "Status": key = "p.Status"; name = "p.Status"; break;
                default: key = "CAST(ISNULL(d.DepartmentID, 0) AS NVARCHAR(20))"; name = "ISNULL(d.DepartmentName, 'Unassigned')"; break;
            }
            var sql = $@"
                SELECT {key} AS GroupKey, {name} AS GroupName, COUNT(DISTINCT p.EmployeeId) AS Employees,
                       SUM(p.GrossSalary) AS Gross, SUM(p.TotalDeduction) AS Deductions, SUM(p.NetSalary) AS Net, SUM(p.PaidAmount) AS Paid,
                       MIN(pp.StartDate) AS SortDate
                FROM [payroll].[Payrolls] p
                INNER JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
                INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                LEFT JOIN [hr].[Departments] d ON d.DepartmentID = e.DepartmentID
                WHERE (@periodId IS NULL OR p.PeriodId = @periodId)
                  AND (@fromDate IS NULL OR pp.EndDate >= @fromDate)
                  AND (@toDate IS NULL OR pp.StartDate <= @toDate)
                GROUP BY {key}, {name}
                ORDER BY {(groupBy == "Period" ? "MIN(pp.StartDate) DESC" : "2")}";
            using (var con = CreateConnection())
                return await con.QueryAsync<PayrollReportRow>(sql, new { periodId, fromDate, toDate });
        }

        /// <summary>Deductions per component (tax, provident fund, loan, unpaid leave ...).</summary>
        public async Task<IEnumerable<PayrollReportRow>> GetDeductionReportAsync(int? periodId, DateTime? fromDate, DateTime? toDate)
        {
            const string sql = @"
                SELECT CAST(c.ComponentId AS NVARCHAR(20)) AS GroupKey, c.Name AS GroupName, COUNT(DISTINCT p.EmployeeId) AS Employees,
                       CAST(0 AS DECIMAL(18,2)) AS Gross, SUM(d.Amount) AS Deductions, CAST(0 AS DECIMAL(18,2)) AS Net, CAST(0 AS DECIMAL(18,2)) AS Paid
                FROM [payroll].[PayrollDetails] d
                INNER JOIN [payroll].[Payrolls] p ON p.PayrollId = d.PayrollId
                INNER JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
                INNER JOIN [payroll].[SalaryComponents] c ON c.ComponentId = d.ComponentId
                WHERE d.ComponentType = 'Deduction'
                  AND (@periodId IS NULL OR p.PeriodId = @periodId)
                  AND (@fromDate IS NULL OR pp.EndDate >= @fromDate)
                  AND (@toDate IS NULL OR pp.StartDate <= @toDate)
                GROUP BY c.ComponentId, c.Name
                ORDER BY c.Name";
            using (var con = CreateConnection())
                return await con.QueryAsync<PayrollReportRow>(sql, new { periodId, fromDate, toDate });
        }

        /// <summary>Paid salary per payment month (HR monthly payment summary).</summary>
        public async Task<IEnumerable<PayrollReportRow>> GetMonthlyPaymentSummaryAsync(DateTime? fromDate, DateTime? toDate, int? employeeId)
        {
            const string sql = @"
                SELECT CONVERT(CHAR(7), sp.PaymentDate, 126) AS GroupKey,
                       DATENAME(MONTH, MIN(sp.PaymentDate)) + ' ' + CAST(YEAR(MIN(sp.PaymentDate)) AS NVARCHAR(4)) AS GroupName,
                       COUNT(DISTINCT p.EmployeeId) AS Employees, CAST(0 AS DECIMAL(18,2)) AS Gross, CAST(0 AS DECIMAL(18,2)) AS Deductions,
                       SUM(sp.Amount) AS Net, SUM(sp.Amount) AS Paid
                FROM [payroll].[SalaryPayments] sp
                INNER JOIN [payroll].[Payrolls] p ON p.PayrollId = sp.PayrollId
                WHERE sp.Status = 'Paid'
                  AND (@fromDate IS NULL OR sp.PaymentDate >= @fromDate)
                  AND (@toDate IS NULL OR sp.PaymentDate <= @toDate)
                  AND (@employeeId IS NULL OR p.EmployeeId = @employeeId)
                GROUP BY CONVERT(CHAR(7), sp.PaymentDate, 126)
                ORDER BY 1 DESC";
            using (var con = CreateConnection())
                return await con.QueryAsync<PayrollReportRow>(sql, new { fromDate, toDate, employeeId });
        }

        /// <summary>Posted journal lines of one account with running balance (debit - credit).</summary>
        public async Task<IEnumerable<SalaryLedgerRow>> GetAccountLedgerAsync(int accountId, DateTime? fromDate, DateTime? toDate)
        {
            const string sql = @"
                SELECT t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description,
                       a.AccountCode, a.AccountName, td.Debit, td.Credit,
                       ISNULL(ob.Opening, 0) + SUM(td.Debit - td.Credit) OVER (ORDER BY t.TransactionDate, t.TransactionID, td.DetailID ROWS UNBOUNDED PRECEDING) AS RunningBalance
                FROM [Account].[TransactionDetails] td
                INNER JOIN [Account].[Transactions] t ON t.TransactionID = td.TransactionID
                INNER JOIN [Account].[Accounts] a ON a.AccountID = td.AccountID
                OUTER APPLY (SELECT SUM(d2.Debit - d2.Credit) AS Opening
                             FROM [Account].[TransactionDetails] d2
                             INNER JOIN [Account].[Transactions] t2 ON t2.TransactionID = d2.TransactionID
                             WHERE d2.AccountID = @accountId AND d2.IsDeleted = 0 AND t2.IsDeleted = 0 AND ISNULL(t2.Status, '') <> 'Rejected'
                               AND @fromDate IS NOT NULL AND t2.TransactionDate < @fromDate) ob
                WHERE td.AccountID = @accountId AND td.IsDeleted = 0 AND t.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
                  AND (@fromDate IS NULL OR t.TransactionDate >= @fromDate)
                  AND (@toDate IS NULL OR t.TransactionDate <= @toDate)
                ORDER BY t.TransactionDate, t.TransactionID";
            using (var con = CreateConnection())
                return await con.QueryAsync<SalaryLedgerRow>(sql, new { accountId, fromDate, toDate });
        }

        /// <summary>Payroll / salary payment / loan journals (salary transaction history).</summary>
        public async Task<IEnumerable<SalaryLedgerRow>> GetSalaryJournalsAsync(DateTime? fromDate, DateTime? toDate)
        {
            const string sql = @"
                SELECT t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description,
                       a.AccountCode, a.AccountName, td.Debit, td.Credit, t.Status AS MappingKey
                FROM [Account].[Transactions] t
                INNER JOIN [Account].[TransactionDetails] td ON td.TransactionID = t.TransactionID AND td.IsDeleted = 0
                INNER JOIN [Account].[Accounts] a ON a.AccountID = td.AccountID
                WHERE t.IsDeleted = 0
                  AND (t.ReferenceNumber LIKE 'PAY-%' OR t.ReferenceNumber LIKE 'SALPAY-%' OR t.ReferenceNumber LIKE 'LOAN-%'
                       OR t.ReferenceNumber LIKE 'REV-PAY-%' OR t.ReferenceNumber LIKE 'REV-SALPAY-%' OR t.ReferenceNumber LIKE 'REV-LOAN-%')
                  AND (@fromDate IS NULL OR t.TransactionDate >= @fromDate)
                  AND (@toDate IS NULL OR t.TransactionDate <= @toDate)
                ORDER BY t.TransactionDate DESC, t.TransactionID DESC, td.Debit DESC";
            using (var con = CreateConnection())
                return await con.QueryAsync<SalaryLedgerRow>(sql, new { fromDate, toDate });
        }

        /// <summary>
        /// Data problems that must be looked at before a period's payroll is approved (exception report).
        /// Errors block approval; warnings must be reviewed.
        /// </summary>
        public async Task<IEnumerable<PayrollException>> GetPayrollExceptionsAsync(int periodId)
        {
            const string sql = @"
                DECLARE @start DATE, @end DATE;
                SELECT @start = StartDate, @end = EndDate FROM [payroll].[PayrollPeriods] WHERE PeriodId = @periodId;

                -- eligible employees without a payroll
                SELECT NULL AS PayrollId, e.EmployeeID AS EmployeeId, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))) AS EmployeeName,
                       'Warning' AS Severity, 'NOT_GENERATED' AS Code,
                       CASE WHEN NOT EXISTS (SELECT 1 FROM [payroll].[EmployeeSalaryStructures] s WHERE s.EmployeeId = e.EmployeeID AND s.IsActive = 1
                                             AND s.EffectiveFrom <= @end AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @end))
                            THEN 'No payroll: the employee has no salary structure effective at the end of the period.'
                            ELSE 'No payroll generated for this eligible employee.' END AS Message
                FROM [hr].[Employees] e
                WHERE (e.HireDate IS NULL OR e.HireDate <= @end)
                  AND ((e.IsActive = 1 AND (e.TerminationDate IS NULL OR e.TerminationDate >= @start))
                       OR (e.IsActive = 0 AND e.TerminationDate >= @start))
                  AND NOT EXISTS (SELECT 1 FROM [payroll].[Payrolls] p WHERE p.PeriodId = @periodId AND p.EmployeeId = e.EmployeeID)
                UNION ALL
                -- payroll for an employee who left before the period / joins after it
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Error', 'NOT_EMPLOYED',
                       'Employee was not employed in this period (hire ' + ISNULL(CONVERT(VARCHAR(10), e.HireDate, 23), '-') +
                       ', termination ' + ISNULL(CONVERT(VARCHAR(10), e.TerminationDate, 23), '-') + ').'
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                WHERE p.PeriodId = @periodId AND (e.HireDate > @end OR e.TerminationDate < @start)
                UNION ALL
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Error', 'NON_POSITIVE_NET',
                       'Net salary is ' + CONVERT(VARCHAR(30), p.NetSalary) + '.'
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                WHERE p.PeriodId = @periodId AND p.NetSalary <= 0
                UNION ALL
                -- totals that do not match the payroll lines
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Error', 'TOTALS_MISMATCH',
                       'Gross/deduction totals do not match the payroll lines (gross ' + CONVERT(VARCHAR(30), p.GrossSalary) + ' vs lines ' + CONVERT(VARCHAR(30), ISNULL(x.Earn, 0)) + ').'
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                OUTER APPLY (SELECT SUM(CASE WHEN d.ComponentType = 'Earning' THEN d.Amount END) AS Earn,
                                    SUM(CASE WHEN d.ComponentType = 'Deduction' THEN d.Amount END) AS Ded
                             FROM [payroll].[PayrollDetails] d WHERE d.PayrollId = p.PayrollId) x
                WHERE p.PeriodId = @periodId
                  AND (ISNULL(x.Earn, 0) <> p.GrossSalary OR ISNULL(x.Ded, 0) <> p.TotalDeduction OR p.NetSalary <> p.GrossSalary - p.TotalDeduction)
                UNION ALL
                -- gross differs from the salary structure (proration, overtime, bonus or a wrong structure)
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Warning', 'GROSS_DIFFERS',
                       'Gross ' + CONVERT(VARCHAR(30), p.GrossSalary) + ' differs from structure earnings ' + CONVERT(VARCHAR(30), ISNULL(st.Earn, 0)) +
                       ' (check proration, overtime, bonus and the salary structure).'
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                OUTER APPLY (SELECT SUM(s.Amount) AS Earn FROM [payroll].[EmployeeSalaryStructures] s
                             INNER JOIN [payroll].[SalaryComponents] c ON c.ComponentId = s.ComponentId
                             WHERE s.EmployeeId = p.EmployeeId AND s.IsActive = 1 AND c.ComponentType = 'Earning'
                               AND s.EffectiveFrom <= @end AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @end)) st
                WHERE p.PeriodId = @periodId AND p.GrossSalary <> ISNULL(st.Earn, 0)
                UNION ALL
                -- the same component twice in the effective structure (double counting)
                SELECT NULL, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Error', 'DUPLICATE_STRUCTURE',
                       'Component ""' + c.Name + '"" is in the salary structure ' + CAST(COUNT(*) AS VARCHAR(10)) + ' times for this period.'
                FROM [payroll].[EmployeeSalaryStructures] s
                INNER JOIN [hr].[Employees] e ON e.EmployeeID = s.EmployeeId
                INNER JOIN [payroll].[SalaryComponents] c ON c.ComponentId = s.ComponentId
                WHERE s.IsActive = 1 AND s.EffectiveFrom <= @end AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @end)
                GROUP BY e.EmployeeID, e.EmployeeCode, e.FirstName, e.LastName, c.Name
                HAVING COUNT(*) > 1
                UNION ALL
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Warning', 'MISSING_CODE',
                       'Employee has no employee code.'
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                WHERE p.PeriodId = @periodId AND (e.EmployeeCode IS NULL OR LTRIM(RTRIM(e.EmployeeCode)) = '')
                UNION ALL
                SELECT p.PayrollId, e.EmployeeID, e.EmployeeCode, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))), 'Warning', 'NO_PAYMENT_INFO',
                       CASE WHEN pi.EmployeeID IS NULL THEN 'No bank / payment details recorded (HR > Employee salary profile).'
                            ELSE 'Bank payment selected but the account number is empty.' END
                FROM [payroll].[Payrolls] p INNER JOIN [hr].[Employees] e ON e.EmployeeID = p.EmployeeId
                LEFT JOIN [hr].[EmployeePaymentInfo] pi ON pi.EmployeeID = e.EmployeeID
                WHERE p.PeriodId = @periodId
                  AND (pi.EmployeeID IS NULL OR (pi.PaymentMethod = 'Bank' AND ISNULL(pi.AccountNumber, '') = ''))";
            using (var con = CreateConnection())
                return await con.QueryAsync<PayrollException>(sql, new { periodId });
        }

        #endregion

        #region Employees / attendance used by generation

        /// <summary>Employees who were employed for at least one day of the period (includes employees who left during it).</summary>
        public async Task<IEnumerable<Employee>> GetEligibleEmployeesForPeriodAsync(DateTime start, DateTime end)
        {
            const string sql = @"
                SELECT e.* FROM [hr].[Employees] e
                WHERE (e.HireDate IS NULL OR e.HireDate <= @end)
                  AND ((e.IsActive = 1 AND (e.TerminationDate IS NULL OR e.TerminationDate >= @start))
                       OR (e.IsActive = 0 AND e.TerminationDate >= @start))
                ORDER BY e.FirstName, e.LastName";
            using (var con = CreateConnection())
                return await con.QueryAsync<Employee>(sql, new { start = start.Date, end = end.Date });
        }

        /// <summary>
        /// Days marked Absent in attendance inside the period that are not holidays and not covered by an approved
        /// leave (leave is handled separately: paid leave is paid, unpaid leave is deducted as unpaid leave).
        /// HalfDay counts as 0.5.
        /// </summary>
        public async Task<decimal> GetAbsentDaysAsync(int employeeId, DateTime start, DateTime end)
        {
            const string sql = @"
                SELECT ISNULL(SUM(CASE a.Status WHEN 'Absent' THEN 1.0 WHEN 'HalfDay' THEN 0.5 ELSE 0 END), 0)
                FROM [hr].[Attendance] a
                WHERE a.EmployeeID = @employeeId AND a.AttendanceDate BETWEEN @start AND @end
                  AND a.Status IN ('Absent', 'HalfDay')
                  AND NOT EXISTS (SELECT 1 FROM [hr].[Holidays] h WHERE h.HolidayDate = a.AttendanceDate)
                  AND NOT EXISTS (SELECT 1 FROM [hr].[LeaveRequests] lr WHERE lr.EmployeeID = a.EmployeeID AND lr.Status = 'Approved'
                                  AND a.AttendanceDate BETWEEN lr.StartDate AND lr.EndDate)";
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<decimal>(sql, new { employeeId, start = start.Date, end = end.Date });
        }

        /// <summary>Full salary structure history (active and replaced revisions).</summary>
        public async Task<IEnumerable<EmployeeSalaryStructure>> GetSalaryStructureHistoryAsync(int employeeId)
        {
            const string sql = @"
                SELECT s.*, c.Name AS ComponentName, c.ComponentType, c.IsTaxable
                FROM [payroll].[EmployeeSalaryStructures] s
                INNER JOIN [payroll].[SalaryComponents] c ON c.ComponentId = s.ComponentId
                WHERE s.EmployeeId = @employeeId
                ORDER BY s.EffectiveFrom DESC, s.IsActive DESC, c.ComponentType, c.Name";
            using (var con = CreateConnection())
                return await con.QueryAsync<EmployeeSalaryStructure>(sql, new { employeeId });
        }

        #endregion

        #region Loans

        private const string LoanSelect = @"
            SELECT l.*, LTRIM(RTRIM(ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, ''))) AS EmployeeName, e.EmployeeCode,
                   ISNULL((SELECT SUM(lt.Amount) FROM [payroll].[LoanTransactions] lt WHERE lt.LoanId = l.LoanId AND lt.TransactionType = 'Installment'), 0) AS RecoveredAmount
            FROM [payroll].[EmployeeLoans] l
            INNER JOIN [hr].[Employees] e ON e.EmployeeID = l.EmployeeId";

        public async Task<IEnumerable<EmployeeLoan>> GetLoansAsync(int? employeeId, string status)
        {
            var sql = LoanSelect + @"
                WHERE (@employeeId IS NULL OR l.EmployeeId = @employeeId) AND (@status IS NULL OR l.Status = @status)
                ORDER BY l.CreatedDate DESC";
            using (var con = CreateConnection())
                return await con.QueryAsync<EmployeeLoan>(sql, new { employeeId, status = string.IsNullOrWhiteSpace(status) ? null : status });
        }

        public async Task<EmployeeLoan> GetLoanAsync(int loanId)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<EmployeeLoan>(LoanSelect + " WHERE l.LoanId = @loanId", new { loanId });
        }

        public async Task<IEnumerable<LoanTransaction>> GetLoanTransactionsAsync(int loanId)
        {
            const string sql = @"
                SELECT lt.*, pp.Name AS PeriodName, t.ReferenceNumber AS JournalReference
                FROM [payroll].[LoanTransactions] lt
                LEFT JOIN [payroll].[Payrolls] p ON p.PayrollId = lt.PayrollId
                LEFT JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
                LEFT JOIN [Account].[Transactions] t ON t.TransactionID = lt.AccountingTransactionId
                WHERE lt.LoanId = @loanId
                ORDER BY lt.TransactionDate, lt.LoanTransactionID";
            using (var con = CreateConnection())
                return await con.QueryAsync<LoanTransaction>(sql, new { loanId });
        }

        /// <summary>
        /// Approves a pending loan. When a disbursement journal is given (Dr Employee Loan / Cr Cash-Bank) it is posted
        /// and recorded as the loan's Disbursement transaction in the same SQL transaction.
        /// </summary>
        public async Task<bool> ApproveLoanAsync(int loanId, Guid approverId, JournalPostingRequest disbursementJournal, int? paymentAccountId, DateTime disbursedOn)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var loan = await con.QueryFirstOrDefaultAsync<EmployeeLoan>(
                            "SELECT * FROM [payroll].[EmployeeLoans] WITH (UPDLOCK) WHERE LoanId = @loanId", new { loanId }, tran);
                        if (loan == null) throw new InvalidOperationException("Loan not found.");
                        if (loan.Status != LoanStatuses.Pending)
                            throw new InvalidOperationException($"Loan is '{loan.Status}'. Only a pending loan can be approved.");

                        long? journalId = null;
                        if (disbursementJournal != null)
                            journalId = await JournalWriter.InsertAsync(con, tran, disbursementJournal);

                        await con.ExecuteAsync(@"
                            UPDATE [payroll].[EmployeeLoans]
                            SET Status = 'Active', ApprovedBy = @approverId, ApprovedOn = GETDATE(), RemainingBalance = PrincipalAmount,
                                DisbursementTransactionId = @journalId, DisbursedOn = @disbursedOn, PaymentAccountID = @paymentAccountId,
                                UpdatedDate = GETDATE(), UpdatedBy = @approverId
                            WHERE LoanId = @loanId",
                            new { loanId, approverId, journalId, disbursedOn = disbursedOn.Date, paymentAccountId }, tran);

                        await con.ExecuteAsync(@"
                            INSERT INTO [payroll].[LoanTransactions]
                                (LoanId, PayrollId, TransactionType, Amount, TransactionDate, BalanceAfter, AccountingTransactionId, Remarks, CreatedDate, CreatedBy)
                            VALUES (@loanId, NULL, 'Disbursement', @amount, @date, @amount, @journalId, @remarks, GETDATE(), @approverId)",
                            new { loanId, amount = loan.PrincipalAmount, date = disbursedOn.Date, journalId,
                                  remarks = journalId.HasValue ? "Loan disbursed" : "Loan approved (disbursement not posted)", approverId }, tran);

                        tran.Commit();
                        return true;
                    }
                    catch
                    {
                        tran.Rollback();
                        throw;
                    }
                }
            }
        }

        public async Task<bool> RejectLoanAsync(int loanId, Guid userId, string reason)
        {
            using (var con = CreateConnection())
                return await con.ExecuteAsync(@"
                    UPDATE [payroll].[EmployeeLoans]
                    SET Status = 'Rejected', RejectionReason = @reason, UpdatedDate = GETDATE(), UpdatedBy = @userId
                    WHERE LoanId = @loanId AND Status = 'Pending'", new { loanId, userId, reason = Cut(reason, 300) }) > 0;
        }

        /// <summary>Loan installments that unposted payrolls of an employee already include (pending deductions).</summary>
        public async Task<bool> HasPostedInstallmentAsync(int loanId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [payroll].[LoanTransactions] WHERE LoanId = @loanId AND TransactionType = 'Installment'", new { loanId }) > 0;
        }

        #endregion

        private static string Cut(string value, int length)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= length ? value : value.Substring(0, length);
        }
    }

    /// <summary>A salary payment together with its journal and payroll trail entry.</summary>
    public class SalaryPaymentPosting
    {
        public SalaryPayment Payment { get; set; }
        public JournalPostingRequest Journal { get; set; }
        public PayrollAuditTrail Audit { get; set; }
    }
}
