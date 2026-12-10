using Dapper;
using ERP.Common.Models.ViewModels;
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
    /// Aggregated figures for the main dashboard, computed in SQL (no loading of whole tables).
    /// Ledger figures use the same rules as the financial reports: active, not deleted, not rejected journals
    /// and not deleted lines. Sales / posting-setup figures are skipped when those database scripts are not installed.
    /// </summary>
    public class DashboardRepository : IDashboardRepository
    {
        private SqlConnection CreateConnection()
        {
            return new SqlConnection(ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString);
        }

        private const string LedgerLinesSql = @"
            SELECT at.TypeName, ah.HeadName, a.AccountName, td.Debit, td.Credit, t.TransactionDate
            FROM Account.TransactionDetails td
            INNER JOIN Account.Transactions t ON t.TransactionID = td.TransactionID
            INNER JOIN Account.Accounts a ON a.AccountID = td.AccountID
            INNER JOIN Account.AccountHeads ah ON ah.HeadID = a.HeadID
            INNER JOIN Account.AccountTypes at ON at.AccountTypeID = ah.AccountTypeID
            WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'";

        public async Task<DashboardSummary> GetSummaryAsync(int trendMonths)
        {
            trendMonths = Math.Max(3, Math.Min(trendMonths, 24));
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var p = new
            {
                today,
                monthStart,
                lastMonthStart = monthStart.AddMonths(-1),
                yearStart = new DateTime(today.Year, 1, 1),
                trendStart = monthStart.AddMonths(-(trendMonths - 1))
            };

            var s = new DashboardSummary { GeneratedAt = DateTime.Now };

            using (var con = CreateConnection())
            {
                await con.OpenAsync();

                s.SalesEnabled = await con.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('sales.SalesInvoices', 'U')") != null;
                var mappingsInstalled = await con.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('Account.AccountMappings', 'U')") != null;

                await LoadFinanceAsync(con, s, p);
                await LoadJournalsAsync(con, s, p, mappingsInstalled);
                await LoadHrPayrollAsync(con, s, p);
                if (s.SalesEnabled)
                    await LoadSalesAsync(con, s, p);
            }

            // fill empty months so charts always show a continuous axis
            var months = Enumerable.Range(0, trendMonths).Select(i => p.trendStart.AddMonths(i).ToString("yyyy-MM")).ToList();
            s.FinanceTrend = months.Select(m => s.FinanceTrend.FirstOrDefault(r => r.Month == m) ?? new MonthlyFinanceRow { Month = m }).ToList();
            if (s.SalesEnabled)
                s.SalesTrend = months.Select(m => s.SalesTrend.FirstOrDefault(r => r.Month == m) ?? new MonthlySalesRow { Month = m }).ToList();

            return s;
        }

        private static async Task LoadFinanceAsync(IDbConnection con, DashboardSummary s, object p)
        {
            s.Finance = await con.QueryFirstAsync<FinanceKpis>($@"
                ;WITH l AS ({LedgerLinesSql}),
                c AS (
                    SELECT *, CASE
                        WHEN TypeName LIKE '%Asset%' THEN 'A'
                        WHEN TypeName LIKE '%Liabilit%' THEN 'L'
                        WHEN TypeName LIKE '%Equity%' OR TypeName LIKE '%Capital%' THEN 'Q'
                        WHEN TypeName LIKE '%Revenue%' OR TypeName LIKE '%Income%' THEN 'R'
                        WHEN TypeName LIKE '%Expense%' THEN 'E'
                        ELSE 'X' END AS K
                    FROM l)
                SELECT
                    ISNULL(SUM(CASE WHEN K = 'A' THEN Debit - Credit END), 0) AS TotalAssets,
                    ISNULL(SUM(CASE WHEN K = 'L' THEN Credit - Debit END), 0) AS TotalLiabilities,
                    ISNULL(SUM(CASE WHEN K IN ('Q','R','E') THEN Credit - Debit END), 0) AS TotalEquity,
                    ISNULL(SUM(CASE WHEN K = 'A' AND (HeadName LIKE '%cash%' OR HeadName LIKE '%bank%' OR AccountName LIKE '%cash%' OR AccountName LIKE '%bank%')
                                    THEN Debit - Credit END), 0) AS CashAndBank,
                    ISNULL(SUM(CASE WHEN K = 'R' AND TransactionDate >= @monthStart THEN Credit - Debit END), 0) AS RevenueThisMonth,
                    ISNULL(SUM(CASE WHEN K = 'E' AND TransactionDate >= @monthStart THEN Debit - Credit END), 0) AS ExpenseThisMonth,
                    ISNULL(SUM(CASE WHEN K = 'R' AND TransactionDate >= @lastMonthStart AND TransactionDate < @monthStart THEN Credit - Debit END), 0) AS RevenueLastMonth,
                    ISNULL(SUM(CASE WHEN K = 'E' AND TransactionDate >= @lastMonthStart AND TransactionDate < @monthStart THEN Debit - Credit END), 0) AS ExpenseLastMonth,
                    ISNULL(SUM(CASE WHEN K = 'R' AND TransactionDate >= @yearStart THEN Credit - Debit END), 0) AS RevenueYtd,
                    ISNULL(SUM(CASE WHEN K = 'E' AND TransactionDate >= @yearStart THEN Debit - Credit END), 0) AS ExpenseYtd
                FROM c", p);

            s.FinanceTrend = (await con.QueryAsync<MonthlyFinanceRow>($@"
                ;WITH l AS ({LedgerLinesSql})
                SELECT CONVERT(NVARCHAR(7), TransactionDate, 126) AS Month,
                       ISNULL(SUM(CASE WHEN TypeName LIKE '%Revenue%' OR TypeName LIKE '%Income%' THEN Credit - Debit END), 0) AS Revenue,
                       ISNULL(SUM(CASE WHEN TypeName LIKE '%Expense%' THEN Debit - Credit END), 0) AS Expense
                FROM l
                WHERE TransactionDate >= @trendStart
                  AND (TypeName LIKE '%Revenue%' OR TypeName LIKE '%Income%' OR TypeName LIKE '%Expense%')
                GROUP BY CONVERT(NVARCHAR(7), TransactionDate, 126)", p)).ToList();

            s.ExpenseBreakdown = (await con.QueryAsync<NameValueRow>($@"
                ;WITH l AS ({LedgerLinesSql})
                SELECT TOP 8 HeadName AS Name, SUM(Debit - Credit) AS Value
                FROM l
                WHERE TypeName LIKE '%Expense%' AND TransactionDate >= @monthStart
                GROUP BY HeadName
                HAVING SUM(Debit - Credit) > 0
                ORDER BY Value DESC", p)).ToList();
        }

        private static async Task LoadJournalsAsync(IDbConnection con, DashboardSummary s, object p, bool mappingsInstalled)
        {
            s.Journals = await con.QueryFirstAsync<JournalKpis>(@"
                SELECT
                    (SELECT COUNT(*) FROM Account.Transactions WHERE IsDeleted = 0 AND IsActive = 1 AND TransactionDate >= @monthStart
                        AND ISNULL(Status, 'Draft') IN ('Approved','Posted','Reversed','Adjusted')) AS PostedThisMonth,
                    (SELECT COUNT(*) FROM Account.Transactions WHERE IsDeleted = 0 AND IsActive = 1 AND Status = 'PendingApproval') AS PendingApproval,
                    (SELECT COUNT(*) FROM Account.Transactions WHERE IsDeleted = 0 AND IsActive = 1 AND ISNULL(Status, 'Draft') = 'Draft') AS Drafts,
                    (SELECT COUNT(*) FROM Account.Transactions WHERE IsDeleted = 0 AND IsActive = 1 AND Status = 'Rejected') AS Rejected", p);

            if (await con.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('Account.TransactionAdjustments', 'U')") != null)
                s.Journals.AdjustmentsThisMonth = await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM Account.TransactionAdjustments WHERE Status <> 'Cancelled' AND CreatedDate >= @monthStart", p);

            if (mappingsInstalled)
                s.Journals.UnconfiguredPostingKeys = await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM Account.AccountMappings WHERE IsActive = 1 AND AccountID IS NULL");

            s.RecentJournals = (await con.QueryAsync<RecentJournalRow>(@"
                SELECT TOP 8 t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description, ISNULL(t.Status, 'Draft') AS Status,
                       ISNULL((SELECT SUM(d.Debit) FROM Account.TransactionDetails d WHERE d.TransactionID = t.TransactionID AND d.IsDeleted = 0), 0) AS Amount
                FROM Account.Transactions t
                WHERE t.IsDeleted = 0 AND t.IsActive = 1
                ORDER BY t.TransactionDate DESC, t.TransactionID DESC")).ToList();
        }

        private static async Task LoadHrPayrollAsync(IDbConnection con, DashboardSummary s, object p)
        {
            s.HR = await con.QueryFirstAsync<HrKpis>(@"
                SELECT
                    (SELECT COUNT(*) FROM hr.Employees WHERE ISNULL(IsActive, 1) = 1) AS ActiveEmployees,
                    (SELECT COUNT(*) FROM hr.Departments WHERE ISNULL(IsActive, 1) = 1) AS Departments,
                    (SELECT COUNT(*) FROM hr.Employees WHERE ISNULL(IsActive, 1) = 1 AND HireDate >= @monthStart) AS NewHiresThisMonth,
                    (SELECT COUNT(*) FROM hr.LeaveRequests WHERE Status = 'Pending') AS PendingLeaveRequests,
                    (SELECT COUNT(DISTINCT EmployeeID) FROM hr.LeaveRequests WHERE Status = 'Approved' AND @today BETWEEN StartDate AND EndDate) AS OnLeaveToday,
                    (SELECT COUNT(*) FROM hr.Attendance WHERE AttendanceDate = @today AND Status IN ('Present','Late','HalfDay')) AS PresentToday,
                    (SELECT COUNT(*) FROM hr.Attendance WHERE AttendanceDate = @today AND Status = 'Absent') AS AbsentToday,
                    (SELECT COUNT(*) FROM hr.Attendance WHERE AttendanceDate = @today) AS AttendanceMarkedToday", p);

            // Payroll statuses (script 04, CK_Payrolls_Status): Draft, PendingReview, PendingApproval, Approved,
            // PartiallyPaid, Paid, Rejected. Previously this counted the retired 'Generated' / 'Reviewed' statuses
            // (always 0), ignored partially paid salaries and took the newest period even when it lies in the future.
            //   latest period    = latest period that has started (StartDate <= today); if none has started yet,
            //                      the earliest upcoming one. Rejected payrolls are not counted in its totals.
            //   awaiting approval = PendingReview + PendingApproval
            //   approved unpaid  = Approved + PartiallyPaid with something left to pay; amount = SUM(NetSalary - PaidAmount)
            s.Payroll = await con.QueryFirstOrDefaultAsync<PayrollKpis>(@"
                DECLARE @pid INT = (SELECT TOP 1 PeriodId FROM payroll.PayrollPeriods WHERE StartDate <= @today ORDER BY StartDate DESC, PeriodId DESC);
                IF @pid IS NULL SET @pid = (SELECT TOP 1 PeriodId FROM payroll.PayrollPeriods ORDER BY StartDate ASC, PeriodId ASC);
                SELECT
                    (SELECT Name FROM payroll.PayrollPeriods WHERE PeriodId = @pid) AS LatestPeriodName,
                    (SELECT Status FROM payroll.PayrollPeriods WHERE PeriodId = @pid) AS LatestPeriodStatus,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE PeriodId = @pid AND Status <> 'Rejected') AS LatestPeriodEmployees,
                    ISNULL((SELECT SUM(GrossSalary) FROM payroll.Payrolls WHERE PeriodId = @pid AND Status <> 'Rejected'), 0) AS LatestPeriodGross,
                    ISNULL((SELECT SUM(NetSalary) FROM payroll.Payrolls WHERE PeriodId = @pid AND Status <> 'Rejected'), 0) AS LatestPeriodNet,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE Status IN ('PendingReview','PendingApproval')) AS AwaitingApproval,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE Status = 'PendingReview') AS PendingReview,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE Status = 'PendingApproval') AS PendingApproval,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE Status IN ('Approved','PartiallyPaid') AND NetSalary - PaidAmount > 0) AS ApprovedUnpaid,
                    (SELECT COUNT(*) FROM payroll.Payrolls WHERE Status = 'PartiallyPaid' AND NetSalary - PaidAmount > 0) AS PartiallyPaid,
                    ISNULL((SELECT SUM(NetSalary - PaidAmount) FROM payroll.Payrolls WHERE Status IN ('Approved','PartiallyPaid') AND NetSalary - PaidAmount > 0), 0) AS ApprovedUnpaidAmount", p) ?? new PayrollKpis();
        }

        private static async Task LoadSalesAsync(IDbConnection con, DashboardSummary s, object p)
        {
            s.Sales = await con.QueryFirstAsync<SalesKpis>(@"
                SELECT
                    ISNULL((SELECT SUM(TotalAmount - TaxAmount - ShippingCharge) FROM sales.SalesInvoices
                            WHERE Status IN ('Posted','PartiallyPaid','Paid') AND IsDeleted = 0 AND InvoiceDate >= @monthStart), 0) AS SalesThisMonth,
                    ISNULL((SELECT SUM(TotalAmount - TaxAmount - ShippingCharge) FROM sales.SalesInvoices
                            WHERE Status IN ('Posted','PartiallyPaid','Paid') AND IsDeleted = 0 AND InvoiceDate >= @lastMonthStart AND InvoiceDate < @monthStart), 0) AS SalesLastMonth,
                    ISNULL((SELECT SUM(Amount) FROM sales.CustomerPayments WHERE Status = 'Posted' AND PaymentDate >= @monthStart), 0) AS ReceiptsThisMonth,
                    ISNULL((SELECT SUM(Balance) FROM sales.vw_CustomerBalances), 0) AS TotalReceivable,
                    ISNULL((SELECT SUM(BalanceDue) FROM sales.vw_InvoiceOutstanding WHERE DaysOverdue > 0), 0) AS OverdueReceivable,
                    (SELECT COUNT(*) FROM sales.vw_InvoiceOutstanding WHERE DaysOverdue > 0) AS OverdueInvoices,
                    (SELECT COUNT(*) FROM sales.SalesInvoices WHERE Status = 'Draft' AND IsDeleted = 0) AS DraftInvoices,
                    (SELECT COUNT(*) FROM sales.SalesOrders WHERE Status = 'Confirmed' AND IsDeleted = 0) AS OpenOrders,
                    (SELECT COUNT(*) FROM sales.SalesQuotations WHERE Status IN ('Draft','Sent','Accepted') AND IsDeleted = 0) AS OpenQuotations,
                    (SELECT COUNT(*) FROM sales.Customers WHERE IsActive = 1 AND IsDeleted = 0) AS ActiveCustomers,
                    (SELECT COUNT(*) FROM sales.vw_CustomerBalances WHERE CreditLimit > 0 AND Balance > CreditLimit) AS CustomersOverCreditLimit", p);

            s.SalesTrend = (await con.QueryAsync<MonthlySalesRow>(@"
                SELECT Month, SUM(Sales) AS Sales, SUM(Receipts) AS Receipts FROM (
                    SELECT CONVERT(NVARCHAR(7), InvoiceDate, 126) AS Month, TotalAmount - TaxAmount - ShippingCharge AS Sales, CAST(0 AS DECIMAL(18,2)) AS Receipts
                    FROM sales.SalesInvoices WHERE Status IN ('Posted','PartiallyPaid','Paid') AND IsDeleted = 0 AND InvoiceDate >= @trendStart
                    UNION ALL
                    SELECT CONVERT(NVARCHAR(7), ReturnDate, 126), -(TotalAmount - TaxAmount), 0
                    FROM sales.SalesReturns WHERE Status = 'Posted' AND IsDeleted = 0 AND ReturnDate >= @trendStart
                    UNION ALL
                    SELECT CONVERT(NVARCHAR(7), PaymentDate, 126), 0, Amount
                    FROM sales.CustomerPayments WHERE Status = 'Posted' AND PaymentDate >= @trendStart
                ) x GROUP BY Month", p)).ToList();

            s.TopCustomers = (await con.QueryAsync<NameValueRow>(@"
                SELECT TOP 5 c.CustomerName AS Name, SUM(i.TotalAmount - i.TaxAmount - i.ShippingCharge) AS Value
                FROM sales.SalesInvoices i INNER JOIN sales.Customers c ON c.CustomerID = i.CustomerID
                WHERE i.Status IN ('Posted','PartiallyPaid','Paid') AND i.IsDeleted = 0 AND i.InvoiceDate >= @yearStart
                GROUP BY c.CustomerName ORDER BY Value DESC", p)).ToList();

            var aging = (await con.QueryAsync<NameValueRow>(
                "SELECT AgingBucket AS Name, SUM(BalanceDue) AS Value FROM sales.vw_InvoiceOutstanding GROUP BY AgingBucket")).ToList();
            s.ReceivableAging = new[] { "Current", "1-30", "31-60", "61-90", "90+" }
                .Select(b => new NameValueRow { Name = b, Value = aging.FirstOrDefault(a => a.Name == b)?.Value ?? 0 }).ToList();

            s.RecentInvoices = (await con.QueryAsync<RecentInvoiceRow>(@"
                SELECT TOP 6 i.InvoiceID, i.InvoiceNumber, i.InvoiceDate, i.DueDate, c.CustomerName, i.TotalAmount, i.BalanceDue, i.Status
                FROM sales.SalesInvoices i INNER JOIN sales.Customers c ON c.CustomerID = i.CustomerID
                WHERE i.IsDeleted = 0
                ORDER BY i.InvoiceDate DESC, i.InvoiceID DESC")).ToList();
        }
    }
}
