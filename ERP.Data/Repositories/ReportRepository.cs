using Dapper;
using ERP.Common.Models;
using log4net;
using System;
using System.Collections.Generic;
using System.Configuration;

using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public class ReportRepository : IReportRepository
    {
        //private readonly string _connectionString;
        //private static readonly ILog _logger = LogManager.GetLogger(typeof(TransactionsRepository));
        public ReportRepository()
        {
            // _connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
        }

        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }
        public async Task<IEnumerable<FinancialReportItem>> GetIncomeStatement(
      int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate)
        {
            using (var db = CreateConnection())
            {
                // Amounts are signed by the account type's normal balance, so revenue (credit balance)
                // is positive. Previously SUM(Debit - Credit) made revenue negative and net income wrong.
                // ToDate is inclusive for the whole day.
                string sql = @"
             SELECT
                at.TypeName AS Category,
                ah.HeadName AS AccountHead, -- HeadName instead of AccountName
                SUM(CASE WHEN at.NormalBalance = 'C' THEN td.Credit - td.Debit ELSE td.Debit - td.Credit END) AS Amount
            FROM [Account].[Transactions] t
            INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
            INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
            INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
            INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
            WHERE (@OrgID IS NULL OR t.OrganizationID = @OrgID)
                AND t.IsDeleted = 0
                AND t.IsActive = 1
                AND td.IsDeleted = 0
                AND ISNULL(t.Status, '') <> 'Rejected'
                AND (at.TypeName LIKE '%Revenue%' OR at.TypeName LIKE '%Income%' OR at.TypeName LIKE '%Expense%')
                AND (@ProjectId IS NULL OR t.ProjectID = @ProjectId)
                AND (@FromDate IS NULL OR t.TransactionDate >= @FromDate)
                AND (@ToDate IS NULL OR t.TransactionDate < DATEADD(DAY, 1, CAST(@ToDate AS DATE)))
            GROUP BY at.TypeName, ah.HeadName
            ORDER BY at.TypeName, ah.HeadName;";

                var parameters = new
                {
                    OrgID = orgId,
                    ProjectId = projectId,
                    FromDate = fromDate?.Date,
                    ToDate = toDate?.Date
                };

                return await db.QueryAsync<FinancialReportItem>(sql, parameters);
            }
        }

        #region Blance Sheet
        public async Task<IEnumerable<FinancialReportItem>> GetBalanceSheetAsync(int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate)
        {
            using (var db = CreateConnection())
            {
                //string query = @"
                //    SELECT 
                //        A.AccountName,
                //        CASE 
                //            WHEN T.NormalBalance = 'D' THEN 'Asset'
                //            WHEN T.TypeName LIKE '%Liability%' THEN 'Liability'
                //            WHEN T.TypeName LIKE '%Equity%' THEN 'Equity'
                //            ELSE 'Other'
                //        END AS Category,
                //        SUM(ISNULL(D.Debit,0) - ISNULL(D.Credit,0)) AS Amount
                //    FROM [Account].[TransactionDetails] D
                //    INNER JOIN [Account].[Transactions] TR ON D.TransactionID = TR.TransactionID
                //    INNER JOIN [Account].[Accounts] A ON D.AccountID = A.AccountID
                //    INNER JOIN [Account].[AccountHeads] H ON A.HeadID = H.HeadID
                //    INNER JOIN [Account].[AccountTypes] T ON H.AccountTypeID = T.AccountTypeID
                //    WHERE TR.IsDeleted = 0 AND A.IsDeleted = 0
                //    AND (@OrgId IS NULL OR TR.OrganizationID = @OrgId)
                //    AND (@ProjectId IS NULL OR TR.ProjectID = @ProjectId)
                //    AND (@FromDate IS NULL OR TR.TransactionDate >= @FromDate)
                //    AND (@ToDate IS NULL OR TR.TransactionDate <= @ToDate)
                //    GROUP BY A.AccountName, T.TypeName, T.NormalBalance
                //    ORDER BY Category, A.AccountName";
                // A balance sheet is a position AS OF a date: balances are cumulative up to @ToDate
                // (fromDate is intentionally ignored).
                //  - Category is taken from the account TYPE name. Previously every debit-normal account
                //    (including all EXPENSES) was reported as 'Asset' and revenue was dropped as 'Other'.
                //  - Amounts are signed by normal balance (liabilities / equity are positive).
                //  - Net profit of all revenue / expense accounts up to @ToDate is shown under Equity as
                //    'Retained Earnings (Current & Prior Periods)' so that Assets = Liabilities + Equity.
                string query = @"
                    ;WITH lines AS (
                        SELECT T.TypeName, T.NormalBalance, H.HeadName, D.Debit, D.Credit
                        FROM [Account].[TransactionDetails] D
                        INNER JOIN [Account].[Transactions] TR ON D.TransactionID = TR.TransactionID
                        INNER JOIN [Account].[Accounts] A ON D.AccountID = A.AccountID
                        INNER JOIN [Account].[AccountHeads] H ON A.HeadID = H.HeadID
                        INNER JOIN [Account].[AccountTypes] T ON H.AccountTypeID = T.AccountTypeID
                        WHERE TR.IsDeleted = 0 AND TR.IsActive = 1
                          AND D.IsDeleted = 0
                          AND ISNULL(TR.Status, '') <> 'Rejected'
                          AND (@OrgId IS NULL OR TR.OrganizationID = @OrgId)
                          AND (@ProjectId IS NULL OR TR.ProjectID = @ProjectId)
                          AND (@ToDate IS NULL OR TR.TransactionDate < DATEADD(DAY, 1, CAST(@ToDate AS DATE)))
                    ),
                    classified AS (
                        SELECT CASE
                                   WHEN TypeName LIKE '%Asset%'     THEN 'Asset'
                                   WHEN TypeName LIKE '%Liabilit%'  THEN 'Liability'
                                   WHEN TypeName LIKE '%Equity%' OR TypeName LIKE '%Capital%' THEN 'Equity'
                                   WHEN TypeName LIKE '%Revenue%' OR TypeName LIKE '%Income%' OR TypeName LIKE '%Expense%' THEN 'PL'
                                   ELSE CASE WHEN NormalBalance = 'D' THEN 'Asset' ELSE 'Liability' END
                               END AS Category,
                               HeadName,
                               CASE WHEN NormalBalance = 'D' THEN Debit - Credit ELSE Credit - Debit END AS SignedAmount,
                               Credit - Debit AS ProfitAmount
                        FROM lines
                    )
                    SELECT Category, HeadName AS AccountHead, SUM(SignedAmount) AS Amount
                    FROM classified
                    WHERE Category <> 'PL'
                    GROUP BY Category, HeadName
                    HAVING SUM(SignedAmount) <> 0
                    UNION ALL
                    SELECT 'Equity', 'Retained Earnings (Current & Prior Periods)', SUM(ProfitAmount)
                    FROM classified
                    WHERE Category = 'PL'
                    HAVING SUM(ProfitAmount) <> 0
                    ORDER BY Category, AccountHead";

                var result = await db.QueryAsync<FinancialReportItem>(query, new
                {
                    OrgId = orgId,
                    ProjectId = projectId,
                    ToDate = toDate?.Date
                });

                return result;
            }
        }

        #endregion

        #region Cash Flow Report


        //public async Task<CashFlowReport> GetCashFlowReportAsync(ReportFilter filter)
        //{
        //    var report = new CashFlowReport();

        //    // Get project and company names
        //    var projectCompany = await GetProjectCompanyInfo(filter.ProjectId, filter.CompanyId);
        //    report.Project = projectCompany?.ProjectName ?? "All Projects";
        //    report.Company = projectCompany?.CompanyName ?? "All Companies";
        //    report.Report = "Cash Movement Report";
        //    report.Filters = $"Project: {report.Project}";

        //    // Get all activities
        //    var operatingTasks = GetOperatingActivities(filter);
        //    var investingTasks = GetInvestingActivities(filter);
        //    var financingTasks = GetFinancingActivities(filter);
        //    var cashBalanceTask = GetCashBalance(filter);

        //    await Task.WhenAll(operatingTasks, investingTasks, financingTasks, cashBalanceTask);

        //    report.OperatingActivities = await operatingTasks;
        //    report.InvestingActivities = await investingTasks;
        //    report.FinancingActivities = await financingTasks;

        //    // Calculate summary
        //    report.Summary = CalculateSummary(report, await cashBalanceTask);

        //    return report;
        //}

        //private async Task<CashFlowOperating> GetOperatingActivities(ReportFilter filter)
        //{
        //    var sql = @"
        //            -- Net Income (Revenue - Expense)
        //            SELECT 
        //                ISNULL(SUM(CASE WHEN HeadName = 'Revenue' THEN NetAmount ELSE 0 END), 0) -
        //                ISNULL(SUM(CASE WHEN HeadName = 'Expense' THEN NetAmount ELSE 0 END), 0) as NetIncome,

        //                -- Depreciation (specific expense account)
        //                ISNULL(SUM(CASE WHEN AccountName LIKE '%Depreciation%' THEN NetAmount ELSE 0 END), 0) as DepreciationExpense,

        //                -- Changes in working capital
        //                ISNULL(SUM(CASE WHEN HeadName = 'Accounts Receivable' THEN NetAmount ELSE 0 END), 0) as DecreaseInAccountsReceivable,
        //                ISNULL(SUM(CASE WHEN HeadName = 'Inventory' THEN NetAmount ELSE 0 END), 0) as DecreaseInInventory,
        //                ISNULL(SUM(CASE WHEN HeadName = 'Accounts Payable' THEN NetAmount ELSE 0 END), 0) as IncreaseInAccountsPayable
        //            FROM vw_CashFlow_Operating
        //            WHERE (@ProjectId IS NULL OR ProjectID = @ProjectId)
        //            AND (@StartDate IS NULL OR TransactionDate >= @StartDate)
        //            AND (@EndDate IS NULL OR TransactionDate <= @EndDate)";

        //    using (var db = CreateConnection())
        //    {
        //        var result = await db.QueryFirstOrDefaultAsync<CashFlowOperating>(sql, filter);

        //        if (result != null)
        //        {
        //            // For cash flow, we need to adjust the signs properly
        //            result.NetCashFromOperating = result.NetIncome
        //                                        + result.DepreciationExpense
        //                                        - result.DecreaseInAccountsReceivable  // Decrease in AR is positive for cash flow
        //                                        - result.DecreaseInInventory          // Decrease in Inventory is positive for cash flow  
        //                                        + result.IncreaseInAccountsPayable;   // Increase in AP is positive for cash flow
        //        }

        //        return result ?? new CashFlowOperating();
        //    }

        //}

        //private async Task<CashFlowInvesting> GetInvestingActivities(ReportFilter filter)
        //{
        //    var sql = @"
        //    SELECT 
        //        ISNULL(SUM(CASE WHEN AccountName LIKE '%Equipment%' THEN NetAmount ELSE 0 END), 0) as PurchaseOfEquipment,
        //        ISNULL(SUM(CASE WHEN AccountName LIKE '%Fixed Asset%' THEN NetAmount ELSE 0 END), 0) as PurchaseOfFixedAssets
        //    FROM vw_CashFlow_Investing
        //    WHERE (@ProjectId IS NULL OR ProjectID = @ProjectId)
        //    AND (@StartDate IS NULL OR TransactionDate >= @StartDate)
        //    AND (@EndDate IS NULL OR TransactionDate <= @EndDate)";

        //    using (var db = CreateConnection())
        //    {
        //        var result = await db.QueryFirstOrDefaultAsync<CashFlowInvesting>(sql, filter);

        //        if (result != null)
        //        {
        //            // Purchases are typically negative cash flows
        //            result.NetCashFromInvesting = -(result.PurchaseOfEquipment + result.PurchaseOfFixedAssets);
        //        }

        //        return result ?? new CashFlowInvesting();
        //    }

        //}

        //private async Task<CashFlowFinancing> GetFinancingActivities(ReportFilter filter)
        //{
        //    var sql = @"
        //    SELECT 
        //        ISNULL(SUM(CASE WHEN HeadName = 'Long-Term Debt' THEN NetAmount ELSE 0 END), 0) as ProceedsFromLongTermDebt,
        //        ISNULL(SUM(CASE WHEN HeadName = 'Loan' AND AccountName LIKE '%Repayment%' THEN NetAmount ELSE 0 END), 0) as LoanRepayments,
        //        ISNULL(SUM(CASE WHEN HeadName = 'Dividend' THEN NetAmount ELSE 0 END), 0) as DividendPaid
        //    FROM vw_CashFlow_Financing
        //    WHERE (@ProjectId IS NULL OR ProjectID = @ProjectId)
        //    AND (@StartDate IS NULL OR TransactionDate >= @StartDate)
        //    AND (@EndDate IS NULL OR TransactionDate <= @EndDate)";
        //    using (var db = CreateConnection())
        //    {
        //        var result = await db.QueryFirstOrDefaultAsync<CashFlowFinancing>(sql, filter);

        //        if (result != null)
        //        {
        //            result.NetCashFromFinancing = result.ProceedsFromLongTermDebt
        //                                        - result.LoanRepayments
        //                                        - result.DividendPaid;
        //        }

        //        return result ?? new CashFlowFinancing();
        //    }

        //}

        //private async Task<decimal> GetCashBalance(ReportFilter filter)
        //{
        //    var sql = @"
        //    SELECT ISNULL(SUM(td.Debit - td.Credit), 0) as CashBalance
        //    FROM [Account].[Transactions] t
        //    INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
        //    INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
        //    INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
        //    WHERE ah.HeadName = 'Cash'
        //    AND t.IsActive = 1 AND t.IsDeleted = 0
        //    AND (@ProjectId IS NULL OR t.ProjectID = @ProjectId)
        //    AND (@StartDate IS NULL OR t.TransactionDate < @StartDate)";

        //    using (var db = CreateConnection())
        //    {
        //        return await db.ExecuteScalarAsync<decimal>(sql, new
        //        {
        //            filter.ProjectId,
        //            StartDate = filter.StartDate ?? DateTime.MinValue
        //        });
        //    }

        //}

        //private CashFlowSummary CalculateSummary(CashFlowReport report, decimal beginningCash)
        //{
        //    var netChange = report.OperatingActivities.NetCashFromOperating +
        //                   report.InvestingActivities.NetCashFromInvesting +
        //                   report.FinancingActivities.NetCashFromFinancing;

        //    return new CashFlowSummary
        //    {
        //        NetChangeInCash = netChange,
        //        CashAtBeginning = beginningCash,
        //        CashAtEnding = beginningCash + netChange
        //    };
        //}

        //private async Task<dynamic> GetProjectCompanyInfo(int? projectId, int? companyId)
        //{
        //    var sql = @"
        //    SELECT 
        //        p.Name as ProjectName,
        //        o.Name as CompanyName
        //    FROM [Account].[Projects] p
        //    LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
        //    WHERE (@ProjectId IS NULL OR p.ProjectID = @ProjectId)
        //    AND (@CompanyId IS NULL OR o.OrganizationID = @CompanyId)";

        //    using (var db = CreateConnection())
        //    {
        //        return await db.QueryFirstOrDefaultAsync(sql, new { ProjectId = projectId, CompanyId = companyId });
        //    }


        //}
        #endregion

        #region Trial Balance

        public async Task<BalanceSheetReport> GetBalanceSheetReportAsync(ReportFilter filter)
        {
            var report = new BalanceSheetReport();

            // Get project and company info dynamically
            var projectInfo = await GetProjectCompanyInfo(filter.ProjectId, filter.CompanyId);
            report.Company = projectInfo?.CompanyName ?? "All Companies";
            report.Project = projectInfo?.ProjectName ?? "All Projects";
            report.SiteFilter = await GetSiteFilter(filter);
            report.DateRange = await GetDateRange(filter);
            report.Description = $"Project: {report.Project}";

            // Get account balances dynamically from database
            report.AccountBalances = await GetAccountBalances(filter);

            // Calculate totals dynamically
            CalculateTotals(report);

            return report;
        }

        private async Task<List<AccountBalance>> GetAccountBalances(ReportFilter filter)
        {
            // Trial balance computed from the journal lines themselves so the filters work:
            //  - project / company filter on the TRANSACTION (vw_TrialBalance filtered on the account's
            //    own ProjectId/CompanyId, which is empty for shared accounts)
            //  - StartDate / EndDate are applied (previously ignored)
            //  - a balance is shown in the Debit or Credit column by its actual sign, so
            //    Total Debit = Total Credit whenever the books balance.
            var sql = @"
            SELECT
                a.AccountName,
                ah.HeadName AS Category,
                CASE WHEN SUM(td.Debit - td.Credit) > 0 THEN SUM(td.Debit - td.Credit) ELSE 0 END AS DebitBalance,
                CASE WHEN SUM(td.Debit - td.Credit) < 0 THEN -SUM(td.Debit - td.Credit) ELSE 0 END AS CreditBalance,
                CASE WHEN at.NormalBalance = 'D' THEN SUM(td.Debit - td.Credit) ELSE SUM(td.Credit - td.Debit) END AS NetBalance
            FROM [Account].[TransactionDetails] td
            INNER JOIN [Account].[Transactions] t ON td.TransactionID = t.TransactionID
            INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
            INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
            INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
            WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0
              AND ISNULL(t.Status, '') <> 'Rejected'
              AND a.IsDeleted = 0
              AND (@ProjectId IS NULL OR t.ProjectID = @ProjectId)
              AND (@CompanyId IS NULL OR t.OrganizationID = @CompanyId)
              AND (@StartDate IS NULL OR t.TransactionDate >= @StartDate)
              AND (@EndDate IS NULL OR t.TransactionDate < DATEADD(DAY, 1, CAST(@EndDate AS DATE)))
            GROUP BY a.AccountID, a.AccountName, ah.HeadName, at.TypeName, at.NormalBalance
            HAVING SUM(td.Debit - td.Credit) <> 0
            ORDER BY
                CASE
                    WHEN at.TypeName LIKE '%Asset%' THEN 1
                    WHEN at.TypeName LIKE '%Liabilit%' THEN 2
                    WHEN at.TypeName LIKE '%Equity%' THEN 3
                    WHEN at.TypeName LIKE '%Revenue%' OR at.TypeName LIKE '%Income%' THEN 4
                    WHEN at.TypeName LIKE '%Expense%' THEN 5
                    ELSE 6
                END,
                a.AccountName";

            using (var db = CreateConnection())
            {
                var balances = (await db.QueryAsync<AccountBalance>(sql, new
                {
                    filter.ProjectId,
                    filter.CompanyId,
                    StartDate = filter.StartDate?.Date,
                    EndDate = filter.EndDate?.Date
                })).ToList();
                return balances;
            }

        }

        private async Task<string> GetSiteFilter(ReportFilter filter)
        {
            // Get dynamic site filter based on project/company
            var sql = @"
            SELECT TOP 1 
                CONCAT(p.ProjectID, ' / ', o.OrganizationID, ', ', 
                       FORMAT(MIN(t.TransactionDate), 'dd/MM/yyyy')) as SiteFilter
            FROM [Account].[Projects] p
            LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
            LEFT JOIN [Account].[Transactions] t ON p.ProjectID = t.ProjectID
            WHERE (@ProjectId IS NULL OR p.ProjectID = @ProjectId)
            AND (@CompanyId IS NULL OR o.OrganizationID = @CompanyId)
            GROUP BY p.ProjectID, o.OrganizationID";

            using (var db = CreateConnection())
            {
                var result = await db.QueryFirstOrDefaultAsync<string>(sql, filter);
                return result ?? "All Sites";
            }

        }

        private async Task<string> GetDateRange(ReportFilter filter)
        {
            if (filter.StartDate.HasValue && filter.EndDate.HasValue)
            {
                return $"{filter.StartDate.Value:dd/MM/yyyy} - {filter.EndDate.Value:dd/MM/yyyy}";
            }

            // Get date range from transactions
            var sql = @"
            SELECT 
                FORMAT(MIN(TransactionDate), 'dd/MM/yyyy') as StartDate,
                FORMAT(MAX(TransactionDate), 'dd/MM/yyyy') as EndDate
            FROM [Account].[Transactions] t
            WHERE (@ProjectId IS NULL OR t.ProjectID = @ProjectId)
            AND IsActive = 1 AND IsDeleted = 0";

            using (var db = CreateConnection())
            {
                var dateRange = await db.QueryFirstOrDefaultAsync<dynamic>(sql, filter);

                if (dateRange != null && dateRange.StartDate != null && dateRange.EndDate != null)
                {
                    return $"{dateRange.StartDate} - {dateRange.EndDate}";
                }

                return DateTime.Now.ToString("dd/MM/yyyy");
            }

        }

        private void CalculateTotals(BalanceSheetReport report)
        {
            report.TotalDebit = report.AccountBalances.Sum(x => x.DebitBalance);
            report.TotalCredit = report.AccountBalances.Sum(x => x.CreditBalance);

            var totalBalance = report.TotalDebit + report.TotalCredit;
            report.TotalBalanceDescription = $"Total Balance: ${totalBalance:N2}";
        }

        // Additional method to get account categories dynamically
        public async Task<IEnumerable<string>> GetAccountCategoriesAsync()
        {
            var sql = "SELECT DISTINCT HeadName as Category FROM [Account].[AccountHeads] WHERE IsActive = 1 ORDER BY HeadName";

            using (var db = CreateConnection())
            {
                return await db.QueryAsync<string>(sql);

            }
        }

        private async Task<dynamic> GetProjectCompanyInfo(int? projectId, int? companyId)
        {
            var sql = @"
    SELECT TOP 1
        p.Name AS ProjectName,
        o.Name AS CompanyName
    FROM [Account].[Projects] p
    LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
    WHERE 
        (@CompanyId IS NULL OR o.OrganizationID = @CompanyId)
        AND (@ProjectId IS NULL OR p.ProjectID = @ProjectId)
    ORDER BY p.ProjectID ASC";

            using (var db = CreateConnection())
            {
                return await db.QueryFirstOrDefaultAsync(sql, new { ProjectId = projectId, CompanyId = companyId });
            }
        }
        #endregion

        //private async Task<dynamic> GetProjectCompanyInfo(int? projectId, int? companyId)
        //{
        //    var sql = @"
        //    SELECT 
        //        p.Name as ProjectName,
        //        o.Name as CompanyName
        //    FROM [Account].[Projects] p
        //    LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
        //    WHERE (@ProjectId IS NULL OR p.ProjectID = @ProjectId)
        //    AND (@CompanyId IS NULL OR o.OrganizationID = @CompanyId)";

        //    using (var db = CreateConnection())
        //    {
        //        return await db.QueryFirstOrDefaultAsync(sql, new { ProjectId = projectId, CompanyId = companyId });
        //    }


        //}
        public async Task<IEnumerable<Project>> GetProjectsAsync()
        {
            var sql = "SELECT ProjectID, Name FROM [Account].[Projects] WHERE IsActive = 1 AND IsDeleted = 0";

            using (var db = CreateConnection())
            {
                return await db.QueryAsync<Project>(sql);
            }
        }

        public async Task<IEnumerable<Organization>> GetOrganizationsAsync()
        {
            var sql = "SELECT OrganizationID, Name FROM [Account].[Organizations] WHERE IsActive = 1 AND IsDeleted = 0";
            using (var db = CreateConnection())
                return await db.QueryAsync<Organization>(sql);
        }

        #region cash flow
        #region Cash Flow Report

        public async Task<List<CashFlowReport>> GetCashFlowReportAsync(ReportFilter filter)
        {
            // Safe SQL date range
            DateTime sqlMinDate = new DateTime(1753, 1, 1);
            DateTime sqlMaxDate = new DateTime(9999, 12, 31);

            // Ensure safe filter values
            var safeFilter = new ReportFilter
            {
                ProjectId = filter?.ProjectId,
                CompanyId = filter?.CompanyId,
                StartDate = (filter?.StartDate == null || filter.StartDate < sqlMinDate) ? sqlMinDate : filter.StartDate,
                EndDate = (filter?.EndDate == null || filter.EndDate > sqlMaxDate) ? DateTime.Now : filter.EndDate
            };

            // ✅ Multiple project/company support
            var projectCompanies = await GetProjectCompanyListAsync(safeFilter.ProjectId, safeFilter.CompanyId);

            var reports = new List<CashFlowReport>();

            foreach (var pc in projectCompanies)
            {
                var report = new CashFlowReport
                {
                    Project = pc.ProjectName ?? "All Projects",
                    Company = pc.CompanyName ?? "All Companies",
                    Report = "Cash Movement Report",
                    Filters = $"Project: {pc.ProjectName ?? "All"} | Company: {pc.CompanyName ?? "All"}"
                };

                // ✅ Update filter for each pair
                var subFilter = new ReportFilter
                {
                    ProjectId = pc.ProjectID,
                    CompanyId = pc.OrganizationID,
                    StartDate = safeFilter.StartDate,
                    EndDate = safeFilter.EndDate
                };

                // ✅ Run tasks concurrently
                var operatingTask = GetOperatingActivities(subFilter);
                var investingTask = GetInvestingActivities(subFilter);
                var financingTask = GetFinancingActivities(subFilter);
                var cashBalanceTask = GetCashBalance(subFilter);

                await Task.WhenAll(operatingTask, investingTask, financingTask, cashBalanceTask);

                report.OperatingActivities = await operatingTask ?? new CashFlowOperating();
                report.InvestingActivities = await investingTask ?? new CashFlowInvesting();
                report.FinancingActivities = await financingTask ?? new CashFlowFinancing();
                report.Summary = CalculateSummary(report, await cashBalanceTask);

                reports.Add(report);
            }

            return reports;
        }

        private async Task<IEnumerable<dynamic>> GetProjectCompanyListAsync(int? projectId, int? companyId)
        {
            using (var db = CreateConnection())
            {
                // ✅ যদি দুটোই null হয় → সব Org + সব Project
                if (projectId == null && companyId == null)
                {
                    var sqlAll = @"
                SELECT 
                    p.ProjectID,
                    p.Name AS ProjectName,
                    o.OrganizationID,
                    o.Name AS CompanyName
                FROM [Account].[Projects] p
                LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
                ORDER BY o.OrganizationID, p.ProjectID";
                    return await db.QueryAsync(sqlAll);
                }

                // ✅ যদি শুধু Org দেওয়া থাকে → ওই Org-এর সব Project
                if (companyId != null && projectId == null)
                {
                    var sqlOrg = @"
                SELECT 
                    p.ProjectID,
                    p.Name AS ProjectName,
                    o.OrganizationID,
                    o.Name AS CompanyName
                FROM [Account].[Projects] p
                LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
                WHERE o.OrganizationID = @CompanyId
                ORDER BY p.ProjectID";
                    return await db.QueryAsync(sqlOrg, new { CompanyId = companyId });
                }

                // ✅ যদি Project দেওয়া থাকে (specific)
                var sqlSingle = @"
            SELECT 
                p.ProjectID,
                p.Name AS ProjectName,
                o.OrganizationID,
                o.Name AS CompanyName
            FROM [Account].[Projects] p
            LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
            WHERE p.ProjectID = @ProjectId
            ORDER BY p.ProjectID";
                return await db.QueryAsync(sqlSingle, new { ProjectId = projectId });
            }
        }

        private async Task<CashFlowOperating> GetOperatingActivities(ReportFilter filter)
        {
            var sql = @"
        SELECT 
            ISNULL(SUM(CASE WHEN HeadName = 'Revenue' THEN NetAmount ELSE 0 END), 0) -
            ISNULL(SUM(CASE WHEN HeadName = 'Expense' THEN NetAmount ELSE 0 END), 0) AS NetIncome,
            ISNULL(SUM(CASE WHEN AccountName LIKE '%Depreciation%' THEN NetAmount ELSE 0 END), 0) AS DepreciationExpense,
            ISNULL(SUM(CASE WHEN HeadName = 'Accounts Receivable' THEN NetAmount ELSE 0 END), 0) AS DecreaseInAccountsReceivable,
            ISNULL(SUM(CASE WHEN HeadName = 'Inventory' THEN NetAmount ELSE 0 END), 0) AS DecreaseInInventory,
            ISNULL(SUM(CASE WHEN HeadName = 'Accounts Payable' THEN NetAmount ELSE 0 END), 0) AS IncreaseInAccountsPayable
        FROM vw_CashFlow_Operating
        WHERE 
            (@CompanyId IS NULL OR OrganizationID = @CompanyId)
            AND (@ProjectId IS NULL OR ProjectID = @ProjectId)
            AND (TransactionDate BETWEEN @StartDate AND @EndDate)";

            using (var db = CreateConnection())
            {
                var result = await db.QueryFirstOrDefaultAsync<CashFlowOperating>(sql, new
                {
                    CompanyId = filter.CompanyId,
                    ProjectId = filter.ProjectId,
                    StartDate = filter.StartDate,
                    EndDate = filter.EndDate
                });

                if (result != null)
                {
                    result.NetCashFromOperating = result.NetIncome
                                                 + result.DepreciationExpense
                                                 - result.DecreaseInAccountsReceivable
                                                 - result.DecreaseInInventory
                                                 + result.IncreaseInAccountsPayable;
                }

                return result ?? new CashFlowOperating();
            }
        }

        private async Task<CashFlowInvesting> GetInvestingActivities(ReportFilter filter)
        {
            var sql = @"
        SELECT 
            ISNULL(SUM(CASE WHEN AccountName LIKE '%Equipment%' THEN NetAmount ELSE 0 END), 0) AS PurchaseOfEquipment,
            ISNULL(SUM(CASE WHEN AccountName LIKE '%Fixed Asset%' THEN NetAmount ELSE 0 END), 0) AS PurchaseOfFixedAssets
        FROM vw_CashFlow_Investing
        WHERE 
            (@CompanyId IS NULL OR OrganizationID = @CompanyId)
            AND (@ProjectId IS NULL OR ProjectID = @ProjectId)
            AND (TransactionDate BETWEEN @StartDate AND @EndDate)";

            using (var db = CreateConnection())
            {
                var result = await db.QueryFirstOrDefaultAsync<CashFlowInvesting>(sql, new
                {
                    CompanyId = filter.CompanyId,
                    ProjectId = filter.ProjectId,
                    StartDate = filter.StartDate,
                    EndDate = filter.EndDate
                });

                if (result != null)
                {
                    result.NetCashFromInvesting = -(result.PurchaseOfEquipment + result.PurchaseOfFixedAssets);
                }

                return result ?? new CashFlowInvesting();
            }
        }

        private async Task<CashFlowFinancing> GetFinancingActivities(ReportFilter filter)
        {
            var sql = @"
        SELECT 
            ISNULL(SUM(CASE WHEN HeadName = 'Long-Term Debt' THEN NetAmount ELSE 0 END), 0) AS ProceedsFromLongTermDebt,
            ISNULL(SUM(CASE WHEN HeadName = 'Loan' AND AccountName LIKE '%Repayment%' THEN NetAmount ELSE 0 END), 0) AS LoanRepayments,
            ISNULL(SUM(CASE WHEN HeadName = 'Dividend' THEN NetAmount ELSE 0 END), 0) AS DividendPaid
        FROM vw_CashFlow_Financing
        WHERE 
            (@CompanyId IS NULL OR OrganizationID = @CompanyId)
            AND (@ProjectId IS NULL OR ProjectID = @ProjectId)
            AND (TransactionDate BETWEEN @StartDate AND @EndDate)";

            using (var db = CreateConnection())
            {
                var result = await db.QueryFirstOrDefaultAsync<CashFlowFinancing>(sql, new
                {
                    CompanyId = filter.CompanyId,
                    ProjectId = filter.ProjectId,
                    StartDate = filter.StartDate,
                    EndDate = filter.EndDate
                });

                if (result != null)
                {
                    result.NetCashFromFinancing = result.ProceedsFromLongTermDebt
                                                 - result.LoanRepayments
                                                 - result.DividendPaid;
                }

                return result ?? new CashFlowFinancing();
            }
        }

        private async Task<decimal> GetCashBalance(ReportFilter filter)
        {
            var sql = @"
        SELECT ISNULL(SUM(td.Debit - td.Credit), 0) AS CashBalance
        FROM [Account].[Transactions] t
        INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
        INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
        INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
        WHERE ah.HeadName = 'Cash'
          AND t.IsActive = 1 AND t.IsDeleted = 0
          AND (@CompanyId IS NULL OR t.OrganizationID = @CompanyId)
          AND (@ProjectId IS NULL OR t.ProjectID = @ProjectId)
          AND (@StartDate IS NULL OR t.TransactionDate < @StartDate)";

            using (var db = CreateConnection())
            {
                return await db.ExecuteScalarAsync<decimal>(sql, new
                {
                    CompanyId = filter.CompanyId,
                    ProjectId = filter.ProjectId,
                    StartDate = filter.StartDate
                });
            }
        }

        private CashFlowSummary CalculateSummary(CashFlowReport report, decimal beginningCash)
        {
            var netChange = report.OperatingActivities.NetCashFromOperating +
                            report.InvestingActivities.NetCashFromInvesting +
                            report.FinancingActivities.NetCashFromFinancing;

            return new CashFlowSummary
            {
                NetChangeInCash = netChange,
                CashAtBeginning = beginningCash,
                CashAtEnding = beginningCash + netChange
            };
        }

        #endregion

        public async Task<List<CashFlowAll>> GetCashFlowAllAsync(ReportFilter filter)
        {
            using (var connection = CreateConnection())
            {
                var sql = @"SELECT * FROM dbo.vw_CashFlow_All
                WHERE (@OrganizationID IS NULL OR OrganizationID = @OrganizationID)
                  AND (@ProjectID IS NULL OR ProjectID = @ProjectID)
                  AND (@StartDate IS NULL OR TransactionDate >= @StartDate)
                  AND (@EndDate IS NULL OR TransactionDate <= @EndDate)";

                var result = await connection.QueryAsync<CashFlowAll>(sql, new
                {
                    OrganizationID = filter.CompanyId,
                    ProjectID = filter.ProjectId,
                    StartDate = filter.StartDate,
                    EndDate = filter.EndDate
                });

                return result.ToList();
            }

        }
        public async Task<IEnumerable<CashFlowAll>> GetCashFlowAllByFucAsync(ReportFilter filter)
        {
            var sql = @"SELECT * FROM dbo.fn_CashFlowReport(@OrganizationID, @ProjectID, @StartDate, @EndDate)";

            using (var db = CreateConnection())
            {

                var result = await db.QueryAsync<CashFlowAll>(sql, new
                {
                    OrganizationID = filter.CompanyId,
                    ProjectID = filter.ProjectId,
                    StartDate = filter.StartDate,
                    EndDate = filter.EndDate
                });

                return result;


            }

        }
        public async Task<decimal> GetCashAtBeginningAsync(ReportFilter filter)
        {
            using (var db = CreateConnection())
            {
                var sql = @"
                            SELECT SUM(td.Debit - td.Credit) AS CashAtBeginning
                            FROM Account.Transactions t
                            INNER JOIN Account.TransactionDetails td ON t.TransactionID = td.TransactionID
                            INNER JOIN Account.Accounts a ON td.AccountID = a.AccountID
                            WHERE t.IsActive = 1 AND t.IsDeleted = 0
                                AND a.AccountName LIKE '%Cash%'
                                AND t.TransactionDate < @StartDate
                                AND (@OrganizationID IS NULL OR t.OrganizationID = @OrganizationID)
                                AND (@ProjectID IS NULL OR t.ProjectID = @ProjectID);";

                var result = await db.ExecuteScalarAsync<decimal?>(sql, new
                {
                    StartDate = filter.StartDate,
                    OrganizationID = filter.CompanyId,
                    ProjectID = filter.ProjectId
                });

                return result ?? 0;
            }

        }


        #endregion

        #region General Ledger

        public async Task<GLReportResponse> GetGeneralLedgerReport(GLFilterModel filter)
        {
            var response = new GLReportResponse
            {
                Success = false,
                Data = new List<GLAccountGroupModel>(),
                GeneratedOn = DateTime.Now
            };

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    // Set default dates if not provided
                    var startDate = filter.StartDate ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                    var endDate = filter.EndDate ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month,
                        DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month));

                    var parameters = new DynamicParameters();
                    parameters.Add("@OrganizationID", filter.OrganizationID);
                    parameters.Add("@ProjectID", filter.ProjectID);
                    parameters.Add("@AccountTypeID", filter.AccountTypeID);
                    parameters.Add("@HeadID", filter.HeadID);
                    parameters.Add("@StartDate", startDate);
                    parameters.Add("@EndDate", endDate);

                    var sql = @"
                    SELECT 
                        gl.TransactionDate,
                        gl.ReferenceNumber,
                        gl.TransactionDescription as Description,
                        gl.HeadName,
                        gl.Debit,
                        gl.Credit,
                        gl.RunningBalance,
                        gl.AccountID,
                        gl.AccountName,
                        gl.AccountCode,
                        gl.TypeName
                    FROM [dbo].[vw_GeneralLedgerWithRunningBalance] gl
                    WHERE 1=1
                        AND (@OrganizationID IS NULL OR gl.OrganizationID = @OrganizationID)
                        AND (@ProjectID IS NULL OR gl.ProjectID = @ProjectID)
                        AND (@AccountTypeID IS NULL OR EXISTS (
                            SELECT 1 FROM [Account].[AccountHeads] ah 
                            INNER JOIN [Account].[Accounts] a ON ah.HeadID = a.HeadID 
                            WHERE a.AccountID = gl.AccountID AND ah.AccountTypeID = @AccountTypeID
                        ))
                        AND (@HeadID IS NULL OR EXISTS (
                            SELECT 1 FROM [Account].[Accounts] a 
                            WHERE a.AccountID = gl.AccountID AND a.HeadID = @HeadID
                        ))
                        AND gl.TransactionDate BETWEEN @StartDate AND @EndDate
                    ORDER BY gl.AccountID, gl.TransactionDate, gl.TransactionID";

                    var results = await connection.QueryAsync<dynamic>(sql, parameters);

                    // Group by Account
                    var accountGroups = results.GroupBy(r => new
                    {
                        AccountID = (int)r.AccountID,
                        AccountName = (string)r.AccountName,
                        AccountCode = (string)r.AccountCode,
                        TypeName = (string)r.TypeName,
                        HeadName = (string)r.HeadName
                    });

                    foreach (var group in accountGroups)
                    {
                        var accountGroup = new GLAccountGroupModel
                        {
                            AccountID = group.Key.AccountID,
                            AccountName = group.Key.AccountName,
                            AccountCode = group.Key.AccountCode,
                            HeadName = group.Key.HeadName,
                            TypeName = group.Key.TypeName,
                            Transactions = new List<GLItemModel>(),
                            FinalBalance = 0
                        };

                        var transactions = group.Select(t => new GLItemModel
                        {
                            TransactionDate = (DateTime)t.TransactionDate,
                            ReferenceNumber = (string)t.ReferenceNumber,
                            Description = (string)t.Description,
                            HeadName = (string)t.HeadName,
                            Debit = (decimal)t.Debit,
                            Credit = (decimal)t.Credit,
                            RunningBalance = (decimal)t.RunningBalance
                        }).OrderBy(t => t.TransactionDate).ToList();

                        accountGroup.Transactions = transactions;
                        accountGroup.FinalBalance = transactions.LastOrDefault()?.RunningBalance ?? 0;

                        response.Data.Add(accountGroup);
                    }

                    response.Success = true;
                    response.Message = "General Ledger report generated successfully";
                }
            }
            catch (SqlException sqlEx)
            {
                response.Success = false;
                response.Message = $"Database error: {sqlEx.Message}";
                // Log the exception
                System.Diagnostics.Trace.TraceError($"SQL Error in GeneralLedgerRepository: {sqlEx}");
            }
            catch (Exception ex)
            {
                response.Success = false;
                response.Message = $"An error occurred: {ex.Message}";
                // Log the exception
                System.Diagnostics.Trace.TraceError($"Error in GeneralLedgerRepository: {ex}");
            }

            return response;
        }

        public async Task<GLReportResponse> GetGeneralLedgerReportWithPagination(GLFilterModel filter)
        {
            var response = new GLReportResponse
            {
                Success = false,
                Data = new List<GLAccountGroupModel>(),
                Pagination = new PaginationInfo
                {
                    PageNumber = filter.PageNumber,
                    PageSize = filter.PageSize
                },
                GeneratedOn = DateTime.Now
            };

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    var parameters = new DynamicParameters();
                    parameters.Add("@OrganizationID", filter.OrganizationID);
                    parameters.Add("@ProjectID", filter.ProjectID);
                    parameters.Add("@AccountTypeID", filter.AccountTypeID);
                    parameters.Add("@HeadID", filter.HeadID);
                    parameters.Add("@StartDate", filter.StartDate);
                    parameters.Add("@EndDate", filter.EndDate);
                    parameters.Add("@PageNumber", filter.PageNumber);
                    parameters.Add("@PageSize", filter.PageSize);
                    parameters.Add("@TotalAccounts", dbType: DbType.Int32, direction: ParameterDirection.Output);

                    var results = await connection.QueryAsync<dynamic>(
                        "[Account].[sp_GetGeneralLedgerByAccountPaged]",
                        parameters,
                        commandType: CommandType.StoredProcedure
                    );

                    // Get total count from output parameter
                    var totalAccounts = parameters.Get<int>("@TotalAccounts");
                    response.Pagination.TotalCount = totalAccounts;

                    // Group by Account
                    var accountGroups = results.GroupBy(r => new
                    {
                        AccountID = (int)r.AccountID,
                        AccountName = (string)r.AccountName,
                        AccountCode = (string)r.AccountCode,
                        TypeName = (string)r.TypeName,
                        HeadName = (string)r.HeadName,
                        NormalBalance = (string)r.NormalBalance
                    });

                    foreach (var group in accountGroups)
                    {
                        var accountGroup = new GLAccountGroupModel
                        {
                            AccountID = group.Key.AccountID,
                            AccountName = group.Key.AccountName,
                            AccountCode = group.Key.AccountCode,
                            HeadName = group.Key.HeadName,
                            TypeName = group.Key.TypeName,
                            NormalBalance = group.Key.NormalBalance,
                            Transactions = new List<GLItemModel>(),
                            FinalBalance = 0
                        };

                        var transactions = group
                            .Where(t => t.TransactionDate != null)
                            .Select(t => new GLItemModel
                            {
                                TransactionDate = (DateTime)t.TransactionDate,
                                ReferenceNumber = (string)t.ReferenceNumber,
                                Description = (string)t.TransactionDescription,
                                HeadName = (string)t.HeadName,
                                Debit = (decimal)t.Debit,
                                Credit = (decimal)t.Credit,
                                RunningBalance = (decimal)t.RunningBalance
                            })
                            .OrderBy(t => t.TransactionDate)
                            .ToList();

                        accountGroup.Transactions = transactions;
                        accountGroup.FinalBalance = transactions.LastOrDefault()?.RunningBalance ?? 0;

                        response.Data.Add(accountGroup);
                    }

                    response.Success = true;
                    response.Message = $"General Ledger report generated successfully. Showing {response.Data.Count} accounts out of {totalAccounts} total.";
                }
            }
            catch (SqlException sqlEx)
            {
                response.Success = false;
                response.Message = $"Database error: {sqlEx.Message}";
                System.Diagnostics.Trace.TraceError($"SQL Error in GeneralLedgerRepository: {sqlEx}");
            }
            catch (Exception ex)
            {
                response.Success = false;
                response.Message = $"An error occurred: {ex.Message}";
                System.Diagnostics.Trace.TraceError($"Error in GeneralLedgerRepository: {ex}");
            }

            return response;
        }

        // Additional method for getting filter dropdown data
        public async Task<GLFilterData> GetFilterData()
        {
            var filterData = new GLFilterData();

            try
            {
                using (var connection = CreateConnection())
                {
                    // Get Organizations
                    filterData.Organizations = (await connection.QueryAsync<DropdownItem>(
                        "SELECT OrganizationID as Value, Name as Text FROM [Account].[Organizations] WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY Name"
                    )).ToList();

                    // Get Projects
                    filterData.Projects = (await connection.QueryAsync<DropdownItem>(
                        "SELECT ProjectID as Value, Name as Text FROM [Account].[Projects] WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY Name"
                    )).ToList();

                    // Get Account Types
                    filterData.AccountTypes = (await connection.QueryAsync<DropdownItem>(
                        "SELECT AccountTypeID as Value, TypeName as Text FROM [Account].[AccountTypes] WHERE IsActive = 1 ORDER BY TypeName"
                    )).ToList();

                    // Get Account Heads
                    filterData.AccountHeads = (await connection.QueryAsync<DropdownItem>(
                        "SELECT HeadID as Value, HeadName as Text FROM [Account].[AccountHeads] WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY HeadName"
                    )).ToList();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError($"Error in GetFilterData: {ex}");
            }

            return filterData;
        }
        #endregion

        #region JournalEntries
        public async Task<JournalEntryResponse> GetJournalEntries(JournalEntryFilterModel filter)
        {
            try
            {
                // Validate input
                if (filter == null)
                    throw new ArgumentNullException(nameof(filter), "Filter cannot be null");

                using (var connection = CreateConnection())
                {
                    //await connection.OpenAsync().ConfigureAwait(false);
                    var parameters = new DynamicParameters();

                    parameters.Add("@OrganizationID", filter.OrganizationID);
                    parameters.Add("@ProjectID", filter.ProjectID);
                    parameters.Add("@AccountID", filter.AccountID);
                    parameters.Add("@HeadID", filter.HeadID);
                    parameters.Add("@TypeID", filter.TypeID);
                    parameters.Add("@StartDate", filter.StartDate);
                    parameters.Add("@EndDate", filter.EndDate);
                    parameters.Add("@PageNumber", filter.PageNumber);
                    parameters.Add("@PageSize", filter.PageSize);
                    parameters.Add("@TotalCount", dbType: DbType.Int32, direction: ParameterDirection.Output);

                    //// ✅ Use async Dapper method
                    //var entries = (await connection.QueryAsync<JournalEntryModel>(
                    //    "[Account].[GetJournalEntries]",
                    //    parameters,
                    //    commandType: CommandType.StoredProcedure,
                    //    commandTimeout: 30
                    //)).ToList();

                    // ✅ Use async Dapper method with ConfigureAwait(false)
                    var entries = (await connection.QueryAsync<JournalEntryModel>(
                        "[Account].[GetJournalEntries]",
                        parameters,
                        commandType: CommandType.StoredProcedure,
                        commandTimeout: 30
                    )).ToList() ?? new List<JournalEntryModel>(); 

                    var totalCount = parameters.Get<int>("@TotalCount");

                    return new JournalEntryResponse
                    {
                        JournalEntries = entries,
                        TotalCount = totalCount,
                        PageNumber = filter.PageNumber,
                        PageSize = filter.PageSize
                    };
                }
            }
            catch (SqlException sqlEx)
            {
                System.Diagnostics.Debug.WriteLine($"SQL Error in GetJournalEntries: {sqlEx}");
                throw new Exception($"Database error while fetching journal entries: {sqlEx.Message}", sqlEx);
            }
            catch (InvalidOperationException invEx)
            {
                System.Diagnostics.Debug.WriteLine($"Operation Error in GetJournalEntries: {invEx}");
                throw new Exception($"Operation error: {invEx.Message}", invEx);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Unexpected Error in GetJournalEntries: {ex}");
                throw new Exception($"Unexpected error while fetching journal entries: {ex.Message}", ex);
            }
            
        }

       
        public async Task<JournalEntryResponse> GetJournalEntriesV3(JournalEntryFilterModel filter)
        {
            try
            {
                using (var connection = CreateConnection())
                {

                    // Validate input
                    if (filter == null)
                        throw new ArgumentNullException(nameof(filter), "Filter cannot be null");


                    //  await connection.OpenAsync().ConfigureAwait(false);
                    connection.Open();

                    // প্রথমে parameters ছাড়া test করুন
                    var simpleCountQuery = "SELECT COUNT(*) FROM [Account].[vw_JournalEntries]";
                    try
                    {
                        var totalCount2 = await connection.ExecuteScalarAsync<int>(simpleCountQuery);
                        Console.WriteLine($"Simple Count: {totalCount2}");
                    }
                    catch (Exception simpleEx)
                    {
                        Console.WriteLine($"Simple Count Error: {simpleEx.Message}");

                        // View access check
                        var viewCheckQuery = "SELECT TOP 1 * FROM [Account].[vw_JournalEntries]";
                        try
                        {
                            var testRecord = await connection.QueryFirstOrDefaultAsync<object>(viewCheckQuery);
                            Console.WriteLine($"View access: {(testRecord != null ? "Success" : "No records")}");
                        }
                        catch (Exception viewEx)
                        {
                            Console.WriteLine($"View access error: {viewEx.Message}");
                        }
                    }

                    // Base query
                    var baseQuery = @"
                FROM [Account].[vw_JournalEntries] je
                WHERE (@OrganizationID IS NULL OR je.OrganizationID = @OrganizationID)
                    AND (@ProjectID IS NULL OR je.ProjectID = @ProjectID)
                    AND (@AccountID IS NULL OR je.AccountID = @AccountID)
                    AND (@HeadID IS NULL OR je.HeadID = @HeadID)
                    AND (@TypeID IS NULL OR je.AccountTypeID = @TypeID)
                    AND (@StartDate IS NULL OR je.TransactionDate >= @StartDate)
                    AND (@EndDate IS NULL OR je.TransactionDate < DATEADD(DAY, 1, @EndDate))";

                    // Parameters
                    var parameters = new DynamicParameters();
                    parameters.Add("@OrganizationID", filter.OrganizationID);
                    parameters.Add("@ProjectID", filter.ProjectID);
                    parameters.Add("@AccountID", filter.AccountID);
                    parameters.Add("@HeadID", filter.HeadID);
                    parameters.Add("@TypeID", filter.TypeID);
                    parameters.Add("@StartDate", filter.StartDate);
                    parameters.Add("@EndDate", filter.EndDate);

                    // Count query
                    var countQuery = $"SELECT COUNT(*) {baseQuery}";
                    var totalCount = await connection.ExecuteScalarAsync<int>(countQuery, parameters);

                    // Data query with pagination
                    var dataQuery = $@"
                SELECT 
                    DetailID,
                    TransactionID,
                    TransactionDate,
                    [Description],
                    ReferenceNumber,
                    AccountID,
                    AccountName,
                    AccountCode,
                    HeadID,
                    HeadName,
                    AccountTypeID,
                    TypeName,
                    NormalBalance,
                    ProjectID,
                    ProjectName,
                    OrganizationID,
                    OrganizationName,
                    Debit,
                    Credit,
                    CreatedDate,
                    EntryType
                {baseQuery}
                ORDER BY je.TransactionDate DESC, je.TransactionID DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

                    parameters.Add("@Offset", (filter.PageNumber - 1) * filter.PageSize);
                    parameters.Add("@PageSize", filter.PageSize);

                    var entries = (await connection.QueryAsync<JournalEntryModel>(dataQuery, parameters)).ToList();

                    return new JournalEntryResponse
                    {
                        JournalEntries = entries,
                        TotalCount = totalCount,
                        PageNumber = filter.PageNumber,
                        PageSize = filter.PageSize
                    };
                }
            }
            catch (SqlException sqlEx)
            {
                System.Diagnostics.Debug.WriteLine($"SQL Error in GetARAgingReportAsync: {sqlEx}");
                throw new Exception($"Database error while fetching journal entries: {sqlEx.Message}", sqlEx);
            }
            catch (InvalidOperationException invEx)
            {
                throw new Exception($"Operation error in GetJournalEntries: {invEx.Message}", invEx);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Unexpected Error in GetARAgingReportAsync: {ex}");
                throw new Exception($"Unexpected error in GetJournalEntries: {ex.Message}", ex);
            }
        }

    
        #endregion

        #region ARAging
        public async Task<ARAgingResponse> GetARAgingReportAsync(ARAgingFilterModel filter)
        {
            try
            {
                // Validate input
                if (filter == null)
                    throw new ArgumentNullException(nameof(filter), "Filter cannot be null");

                using (var connection = CreateConnection())
                {
                    var parameters = new DynamicParameters();
                    parameters.Add("@OrganizationID", filter.OrganizationID);
                    parameters.Add("@ProjectID", filter.ProjectID);
                    parameters.Add("@AccountID", filter.AccountID);
                    parameters.Add("@CustomerID", filter.CustomerID);
                    parameters.Add("@AsOfDate", filter.AsOfDate);
                    parameters.Add("@StartDate", filter.StartDate);
                    parameters.Add("@EndDate", filter.EndDate);
                    parameters.Add("@PageNumber", filter.PageNumber);
                    parameters.Add("@PageSize", filter.PageSize);
                    parameters.Add("@TotalCount", dbType: DbType.Int32, direction: ParameterDirection.Output);

                    var agingData = (await connection.QueryAsync<ARAgingModel>(
                        "[Account].[usp_GetARAgingReport]",
                        parameters,
                        commandType: CommandType.StoredProcedure
                    )).ToList();

                    var totalCount = parameters.Get<int>("@TotalCount");

                    // Calculate summary totals
                    var response = new ARAgingResponse
                    {
                        ARAgingData = agingData,
                        TotalCount = totalCount,
                        PageNumber = filter.PageNumber,
                        PageSize = filter.PageSize,
                        TotalCurrent = agingData.Sum(x => x.CurrentAmount),
                        Total31_60 = agingData.Sum(x => x.Days31_60),
                        Total61_90 = agingData.Sum(x => x.Days61_90),
                        TotalOver90 = agingData.Sum(x => x.DaysOver90),
                        GrandTotal = agingData.Sum(x => x.TotalAmount)
                    };

                    return response;
                }
            }
            catch (SqlException sqlEx)
            {
                System.Diagnostics.Debug.WriteLine($"SQL Error in GetARAgingReportAsync: {sqlEx}");
                throw new Exception($"Database error while fetching AR aging report: {sqlEx.Message}", sqlEx);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Unexpected Error in GetARAgingReportAsync: {ex}");
                throw new Exception($"Unexpected error while fetching AR aging report: {ex.Message}", ex);
            }
        
        }
        #endregion

    }
}

