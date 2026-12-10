// ERP.Web/Controllers/Api/ReportApiController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Mvc;
using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Service.Interfaces;
using ERP.Web.Controllers.Api;
using ERP.Web.Handlers;
using log4net;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/report")]
    [JwtAuthentication(ErpRoles.FinancialReports)]
    public class ReportApiController : BaseApiController
    {
        private readonly IReportService _reportService;

        public ReportApiController()
        {
            _reportService = Mvc.DependencyResolver.Current.GetService<IReportService>();
        }

        public ReportApiController(IReportService reportService, ILog logger)
            : base()
        {
            _reportService = reportService;
            _logger = logger;
        }

        #region Filter Data

        [Http.HttpGet]
        [Http.Route("filter-data")]
        public async Task<IHttpActionResult> GetFilterData()
        {
            try
            {
                var organizations = await _reportService.GetOrganizationsAsync();
                var projects = await _reportService.GetProjectsAsync();

                return SuccessResponse(new
                {
                    organizations = organizations.Select(o => new { o.OrganizationID, o.Name }),
                    projects = projects.Select(p => new { p.ProjectID, p.Name, p.OrganizationID })
                }, "Filter data retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting filter data", ex);
                return ErrorResponse(ex, "Failed to retrieve filter data");
            }
        }

        #endregion

        #region Income Statement

        [Http.HttpGet]
        [Http.Route("income-statement")]
        public async Task<IHttpActionResult> GetIncomeStatement(
            [Http.FromUri] int? orgId = null,
            [Http.FromUri] int? projectId = null,
            [Http.FromUri] DateTime? fromDate = null,
            [Http.FromUri] DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetIncomeStatement(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                var revenues = list.Where(x => x.Category?.Equals("Revenue", StringComparison.OrdinalIgnoreCase) == true);
                var expenses = list.Where(x => x.Category?.Equals("Expense", StringComparison.OrdinalIgnoreCase) == true);

                return SuccessResponse(new
                {
                    revenues = revenues.Select(r => new { r.AccountHead, r.Amount }),
                    expenses = expenses.Select(e => new { e.AccountHead, e.Amount }),
                    totals = new
                    {
                        TotalRevenue = revenues.Sum(r => r.Amount),
                        TotalExpense = expenses.Sum(e => e.Amount),
                        NetIncome = revenues.Sum(r => r.Amount) - expenses.Sum(e => e.Amount)
                    },
                    fromDate = fromDate?.ToString("yyyy-MM-dd"),
                    toDate = toDate?.ToString("yyyy-MM-dd")
                }, "Income statement retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting income statement", ex);
                return ErrorResponse(ex, "Failed to retrieve income statement");
            }
        }

        #endregion

        #region Balance Sheet

        [Http.HttpGet]
        [Http.Route("balance-sheet")]
        public async Task<IHttpActionResult> GetBalanceSheet(
            [Http.FromUri] int? orgId = null,
            [Http.FromUri] int? projectId = null,
            [Http.FromUri] DateTime? fromDate = null,
            [Http.FromUri] DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetBalanceSheetAsync(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                var assets = list.Where(x => x.Category == "Asset").ToList();
                var liabilities = list.Where(x => x.Category == "Liability").ToList();
                var equity = list.Where(x => x.Category == "Equity").ToList();

                return SuccessResponse(new
                {
                    assets = assets.Select(a => new { a.AccountHead, a.Amount }),
                    liabilities = liabilities.Select(l => new { l.AccountHead, l.Amount }),
                    equity = equity.Select(e => new { e.AccountHead, e.Amount }),
                    totals = new
                    {
                        TotalAssets = assets.Sum(a => a.Amount),
                        TotalLiabilities = liabilities.Sum(l => l.Amount),
                        TotalEquity = equity.Sum(e => e.Amount),
                        TotalLiabilitiesAndEquity = liabilities.Sum(l => l.Amount) + equity.Sum(e => e.Amount)
                    },
                    fromDate = fromDate?.ToString("yyyy-MM-dd"),
                    toDate = toDate?.ToString("yyyy-MM-dd")
                }, "Balance sheet retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting balance sheet", ex);
                return ErrorResponse(ex, "Failed to retrieve balance sheet");
            }
        }

        #endregion

        #region Trial Balance

        [Http.HttpPost]
        [Http.Route("trial-balance")]
        public async Task<IHttpActionResult> GetTrialBalance([Http.FromBody] ReportFilter filter)
        {
            try
            {
                var report = await _reportService.GetBalanceSheetReportAsync(filter);
                if (report == null || !report.AccountBalances.Any())
                    return NotFoundResponse("No data found");

                return SuccessResponse(new
                {
                    data = report.AccountBalances.Select(a => new
                    {
                        a.AccountName,
                        a.Category,
                        a.DebitBalance,
                        a.CreditBalance,
                        a.NetBalance
                    }),
                    totals = new
                    {
                        TotalDebit = report.TotalDebit,
                        TotalCredit = report.TotalCredit
                    },
                    company = report.Company,
                    project = report.Project,
                    dateRange = report.DateRange
                }, "Trial balance retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting trial balance", ex);
                return ErrorResponse(ex, "Failed to retrieve trial balance");
            }
        }

        #endregion

        #region General Ledger

        [Http.HttpPost]
        [Http.Route("general-ledger")]
        public async Task<IHttpActionResult> GetGeneralLedger([Http.FromBody] GLFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetGeneralLedgerReportWithPagination(filter);
                if (!result.Success)
                    return BadRequestResponse(result.Message);

                return SuccessResponse(new
                {
                    data = result.Data,
                    pagination = result.Pagination,
                    generatedOn = result.GeneratedOn
                }, "General ledger retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting general ledger", ex);
                return ErrorResponse(ex, "Failed to retrieve general ledger");
            }
        }

        #endregion

        #region Journal Entries

        [Http.HttpPost]
        [Http.Route("journal-entries")]
        public async Task<IHttpActionResult> GetJournalEntries([Http.FromBody] JournalEntryFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetJournalEntries(filter);
                return SuccessResponse(new
                {
                    data = result.JournalEntries,
                    totalCount = result.TotalCount,
                    pageNumber = result.PageNumber,
                    pageSize = result.PageSize,
                    totalPages = result.TotalPages
                }, "Journal entries retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting journal entries", ex);
                return ErrorResponse(ex, "Failed to retrieve journal entries");
            }
        }

        #endregion

        #region AR Aging

        [Http.HttpPost]
        [Http.Route("ar-aging")]
        public async Task<IHttpActionResult> GetARAging([Http.FromBody] ARAgingFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetARAgingReportAsync(filter);
                return SuccessResponse(new
                {
                    data = result.ARAgingData,
                    totalCount = result.TotalCount,
                    pageNumber = result.PageNumber,
                    pageSize = result.PageSize,
                    totalPages = result.TotalPages,
                    totals = new
                    {
                        current = result.TotalCurrent,
                        days31_60 = result.Total31_60,
                        days61_90 = result.Total61_90,
                        daysOver90 = result.TotalOver90,
                        grandTotal = result.GrandTotal
                    }
                }, "AR Aging report retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting AR aging report", ex);
                return ErrorResponse(ex, "Failed to retrieve AR aging report");
            }
        }

        #endregion

        #region Cash Flow Report

        [Http.HttpPost]
        [Http.Route("cash-flow")]
        public async Task<IHttpActionResult> GetCashFlow([Http.FromBody] ReportFilter filter)
        {
            try
            {
                var reports = await _reportService.GetCashFlowReportAsync(filter);

                if (reports == null || !reports.Any())
                    return NotFoundResponse("No data found");

                var combined = new
                {
                    report = "Cash Movement Report",
                    project = filter?.ProjectId == null ? "All Projects" : reports.First().Project,
                    company = filter?.CompanyId == null ? "All Companies" : reports.First().Company,
                    operating = new
                    {
                        netIncome = reports.Sum(r => r.OperatingActivities?.NetIncome ?? 0),
                        depreciation = reports.Sum(r => r.OperatingActivities?.DepreciationExpense ?? 0),
                        decreaseAR = reports.Sum(r => r.OperatingActivities?.DecreaseInAccountsReceivable ?? 0),
                        decreaseInventory = reports.Sum(r => r.OperatingActivities?.DecreaseInInventory ?? 0),
                        increaseAP = reports.Sum(r => r.OperatingActivities?.IncreaseInAccountsPayable ?? 0),
                        netCash = reports.Sum(r => r.OperatingActivities?.NetCashFromOperating ?? 0)
                    },
                    investing = new
                    {
                        purchaseEquipment = reports.Sum(r => r.InvestingActivities?.PurchaseOfEquipment ?? 0),
                        purchaseFixedAssets = reports.Sum(r => r.InvestingActivities?.PurchaseOfFixedAssets ?? 0),
                        netCash = reports.Sum(r => r.InvestingActivities?.NetCashFromInvesting ?? 0)
                    },
                    financing = new
                    {
                        proceedsDebt = reports.Sum(r => r.FinancingActivities?.ProceedsFromLongTermDebt ?? 0),
                        loanRepayments = reports.Sum(r => r.FinancingActivities?.LoanRepayments ?? 0),
                        dividendPaid = reports.Sum(r => r.FinancingActivities?.DividendPaid ?? 0),
                        netCash = reports.Sum(r => r.FinancingActivities?.NetCashFromFinancing ?? 0)
                    },
                    summary = new
                    {
                        netChange = reports.Sum(r => r.Summary?.NetChangeInCash ?? 0),
                        cashBeginning = reports.Sum(r => r.Summary?.CashAtBeginning ?? 0),
                        cashEnding = reports.Sum(r => r.Summary?.CashAtEnding ?? 0)
                    }
                };

                return SuccessResponse(combined, "Cash flow report retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting cash flow report", ex);
                return ErrorResponse(ex, "Failed to retrieve cash flow report");
            }
        }

        #endregion
    }
}