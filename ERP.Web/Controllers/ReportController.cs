// ERP.Web/Controllers/ReportController.cs (Complete Updated Version)
using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Web.Filters;
using ERP.Service.Interfaces;
using ERP.Web.Utilities;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>Financial reports. Phase 3 (D1): FinancialReports roles only (pages, data and PDF / Excel exports).</summary>
    [CustomAuthorize(ErpRoles.FinancialReports)]
    public class ReportController : BaseController
    {
        private readonly IReportService _reportService;
        private readonly ILog _logger;

        public ReportController(IReportService reportService, ILog logger)
        {
            _reportService = reportService;
            _logger = logger;
        }

        #region Common Filter Data

        [HttpGet]
        public async Task<JsonResult> GetFilterData()
        {
            try
            {
                var organizations = await _reportService.GetOrganizationsAsync();
                var projects = await _reportService.GetProjectsAsync();

                return Json(new
                {
                    success = true,
                    organizations = organizations.Select(o => new { o.OrganizationID, o.Name }),
                    projects = projects.Select(p => new { p.ProjectID, p.Name, p.OrganizationID })
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting filter data", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion

        #region Income Statement

        [HttpGet]
        public ActionResult IncomeStatement()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetIncomeStatementData(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetIncomeStatement(orgId, projectId, fromDate, toDate);

                var revenues = data.Where(x => x.Category?.Equals("Revenue", StringComparison.OrdinalIgnoreCase) == true);
                var expenses = data.Where(x => x.Category?.Equals("Expense", StringComparison.OrdinalIgnoreCase) == true);

                return Json(new
                {
                    success = true,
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
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting income statement", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportIncomeStatementPdf(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetIncomeStatement(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                if (!list.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "AccountHead", "Account Head" },
                    { "Amount", "Amount" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(list, "Income Statement", columnMappings);
                var fileName = $"IncomeStatement_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting income statement PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportIncomeStatementExcel(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetIncomeStatement(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                if (!list.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "AccountHead", "Account Head" },
                    { "Amount", "Amount" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(list, "Income Statement", columnMappings);
                var fileName = $"IncomeStatement_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting income statement Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Balance Sheet

        [HttpGet]
        public ActionResult BalanceSheet()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetBalanceSheetData(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetBalanceSheetAsync(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                var assets = list.Where(x => x.Category == "Asset").ToList();
                var liabilities = list.Where(x => x.Category == "Liability").ToList();
                var equity = list.Where(x => x.Category == "Equity").ToList();

                return Json(new
                {
                    success = true,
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
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting balance sheet", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportBalanceSheetPdf(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetBalanceSheetAsync(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                if (!list.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "AccountHead", "Account Head" },
                    { "Amount", "Amount" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(list, "Balance Sheet", columnMappings);
                var fileName = $"BalanceSheet_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting balance sheet PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportBalanceSheetExcel(
            int? orgId = null,
            int? projectId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            try
            {
                var data = await _reportService.GetBalanceSheetAsync(orgId, projectId, fromDate, toDate);
                var list = data.ToList();

                if (!list.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "AccountHead", "Account Head" },
                    { "Amount", "Amount" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(list, "Balance Sheet", columnMappings);
                var fileName = $"BalanceSheet_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting balance sheet Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Cash Flow Report

        [HttpGet]
        public ActionResult CashFlowReport()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> GetCashFlowReport(ReportFilter filter)
        {
            try
            {
                var reports = await _reportService.GetCashFlowReportAsync(filter);

                if (reports == null || !reports.Any())
                    return Json(new { success = false, message = "No data found" });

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

                return Json(new { success = true, data = combined });
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting cash flow report", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportCashFlowPdf(ReportFilter filter)
        {
            try
            {
                var reports = await _reportService.GetCashFlowReportAsync(filter);
                if (reports == null || !reports.Any())
                    return Json(new { success = false, message = "No data found" });

                var data = reports.SelectMany(r => new[]
                {
                    new { Category = "Operating", Item = "Net Income", Amount = r.OperatingActivities?.NetIncome ?? 0 },
                    new { Category = "Operating", Item = "Depreciation", Amount = r.OperatingActivities?.DepreciationExpense ?? 0 },
                    new { Category = "Operating", Item = "Net Cash from Operating", Amount = r.OperatingActivities?.NetCashFromOperating ?? 0 },
                    new { Category = "Investing", Item = "Purchase Equipment", Amount = r.InvestingActivities?.PurchaseOfEquipment ?? 0 },
                    new { Category = "Investing", Item = "Net Cash from Investing", Amount = r.InvestingActivities?.NetCashFromInvesting ?? 0 },
                    new { Category = "Financing", Item = "Proceeds from Debt", Amount = r.FinancingActivities?.ProceedsFromLongTermDebt ?? 0 },
                    new { Category = "Financing", Item = "Net Cash from Financing", Amount = r.FinancingActivities?.NetCashFromFinancing ?? 0 },
                }).ToList();

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "Item", "Item" },
                    { "Amount", "Amount" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(data, "Cash Flow Report", columnMappings);
                var fileName = $"CashFlow_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting cash flow PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportCashFlowExcel(ReportFilter filter)
        {
            try
            {
                var reports = await _reportService.GetCashFlowReportAsync(filter);
                if (reports == null || !reports.Any())
                    return Json(new { success = false, message = "No data found" });

                var data = reports.SelectMany(r => new[]
                {
                    new { Category = "Operating", Item = "Net Income", Amount = r.OperatingActivities?.NetIncome ?? 0 },
                    new { Category = "Operating", Item = "Depreciation", Amount = r.OperatingActivities?.DepreciationExpense ?? 0 },
                    new { Category = "Operating", Item = "Net Cash from Operating", Amount = r.OperatingActivities?.NetCashFromOperating ?? 0 },
                    new { Category = "Investing", Item = "Purchase Equipment", Amount = r.InvestingActivities?.PurchaseOfEquipment ?? 0 },
                    new { Category = "Investing", Item = "Net Cash from Investing", Amount = r.InvestingActivities?.NetCashFromInvesting ?? 0 },
                    new { Category = "Financing", Item = "Proceeds from Debt", Amount = r.FinancingActivities?.ProceedsFromLongTermDebt ?? 0 },
                    new { Category = "Financing", Item = "Net Cash from Financing", Amount = r.FinancingActivities?.NetCashFromFinancing ?? 0 },
                }).ToList();

                var columnMappings = new Dictionary<string, string>
                {
                    { "Category", "Category" },
                    { "Item", "Item" },
                    { "Amount", "Amount" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(data, "Cash Flow Report", columnMappings);
                var fileName = $"CashFlow_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting cash flow Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Trial Balance

        [HttpGet]
        public ActionResult TrialBalance()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> GetTrialBalance(ReportFilter filter)
        {
            try
            {
                var report = await _reportService.GetBalanceSheetReportAsync(filter);
                if (report == null || !report.AccountBalances.Any())
                    return Json(new { success = false, message = "No data found" });

                return Json(new
                {
                    success = true,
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
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting trial balance", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportTrialBalancePdf(ReportFilter filter)
        {
            try
            {
                var report = await _reportService.GetBalanceSheetReportAsync(filter);
                if (report == null || !report.AccountBalances.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "AccountName", "Account" },
                    { "Category", "Category" },
                    { "DebitBalance", "Debit" },
                    { "CreditBalance", "Credit" },
                    { "NetBalance", "Net Balance" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(
                    report.AccountBalances,
                    $"Trial Balance - {report.Company}",
                    columnMappings);
                var fileName = $"TrialBalance_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting trial balance PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportTrialBalanceExcel(ReportFilter filter)
        {
            try
            {
                var report = await _reportService.GetBalanceSheetReportAsync(filter);
                if (report == null || !report.AccountBalances.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "AccountName", "Account" },
                    { "Category", "Category" },
                    { "DebitBalance", "Debit" },
                    { "CreditBalance", "Credit" },
                    { "NetBalance", "Net Balance" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(
                    report.AccountBalances,
                    "Trial Balance",
                    columnMappings);
                var fileName = $"TrialBalance_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting trial balance Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region General Ledger

        [HttpGet]
        public ActionResult GeneralLedger()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> GetGeneralLedger(GLFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetGeneralLedgerReportWithPagination(filter);
                if (!result.Success)
                    return Json(new { success = false, message = result.Message });

                return Json(new
                {
                    success = true,
                    data = result.Data,
                    pagination = result.Pagination,
                    generatedOn = result.GeneratedOn
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting general ledger", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportGeneralLedgerPdf(GLFilterModel filter)
        {
            try
            {
                filter.PageSize = 10000;
                var result = await _reportService.GetGeneralLedgerReportWithPagination(filter);
                if (!result.Success || !result.Data.Any())
                    return Json(new { success = false, message = "No data found" });

                var allData = new List<dynamic>();
                foreach (var account in result.Data)
                {
                    foreach (var trans in account.Transactions)
                    {
                        allData.Add(new
                        {
                            Account = account.AccountName,
                            AccountCode = account.AccountCode,
                            Date = trans.TransactionDate,
                            Reference = trans.ReferenceNumber,
                            Description = trans.Description,
                            Head = trans.HeadName,
                            Debit = trans.Debit,
                            Credit = trans.Credit,
                            Balance = trans.RunningBalance
                        });
                    }
                }

                var columnMappings = new Dictionary<string, string>
                {
                    { "Account", "Account" },
                    { "AccountCode", "Code" },
                    { "Date", "Date" },
                    { "Reference", "Reference" },
                    { "Description", "Description" },
                    { "Head", "Head" },
                    { "Debit", "Debit" },
                    { "Credit", "Credit" },
                    { "Balance", "Balance" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(
                    allData,
                    "General Ledger Report",
                    columnMappings);
                var fileName = $"GeneralLedger_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting general ledger PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportGeneralLedgerExcel(GLFilterModel filter)
        {
            try
            {
                filter.PageSize = 10000;
                var result = await _reportService.GetGeneralLedgerReportWithPagination(filter);
                if (!result.Success || !result.Data.Any())
                    return Json(new { success = false, message = "No data found" });

                var allData = new List<dynamic>();
                foreach (var account in result.Data)
                {
                    foreach (var trans in account.Transactions)
                    {
                        allData.Add(new
                        {
                            Account = account.AccountName,
                            AccountCode = account.AccountCode,
                            Date = trans.TransactionDate,
                            Reference = trans.ReferenceNumber,
                            Description = trans.Description,
                            Head = trans.HeadName,
                            Debit = trans.Debit,
                            Credit = trans.Credit,
                            Balance = trans.RunningBalance
                        });
                    }
                }

                var columnMappings = new Dictionary<string, string>
                {
                    { "Account", "Account" },
                    { "AccountCode", "Code" },
                    { "Date", "Date" },
                    { "Reference", "Reference" },
                    { "Description", "Description" },
                    { "Head", "Head" },
                    { "Debit", "Debit" },
                    { "Credit", "Credit" },
                    { "Balance", "Balance" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(allData, "General Ledger", columnMappings);
                var fileName = $"GeneralLedger_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting general ledger Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Journal Entries

        [HttpGet]
        public ActionResult JournalEntries()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> GetJournalEntries(JournalEntryFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetJournalEntries(filter);
                return Json(new
                {
                    success = true,
                    data = result.JournalEntries,
                    totalCount = result.TotalCount,
                    pageNumber = result.PageNumber,
                    pageSize = result.PageSize,
                    totalPages = result.TotalPages
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting journal entries", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportJournalEntriesPdf(JournalEntryFilterModel filter)
        {
            try
            {
                filter.PageNumber = 1;
                filter.PageSize = 10000;
                var result = await _reportService.GetJournalEntries(filter);

                if (!result.JournalEntries.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "TransactionDate", "Date" },
                    { "ReferenceNumber", "Reference" },
                    { "Description", "Description" },
                    { "AccountName", "Account" },
                    { "AccountCode", "Code" },
                    { "HeadName", "Head" },
                    { "TypeName", "Type" },
                    { "ProjectName", "Project" },
                    { "OrganizationName", "Organization" },
                    { "Debit", "Debit" },
                    { "Credit", "Credit" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(
                    result.JournalEntries,
                    "Journal Entries Report",
                    columnMappings);
                var fileName = $"JournalEntries_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting journal entries PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportJournalEntriesExcel(JournalEntryFilterModel filter)
        {
            try
            {
                filter.PageNumber = 1;
                filter.PageSize = 10000;
                var result = await _reportService.GetJournalEntries(filter);

                if (!result.JournalEntries.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "TransactionDate", "Date" },
                    { "ReferenceNumber", "Reference" },
                    { "Description", "Description" },
                    { "AccountName", "Account" },
                    { "AccountCode", "Code" },
                    { "HeadName", "Head" },
                    { "TypeName", "Type" },
                    { "ProjectName", "Project" },
                    { "OrganizationName", "Organization" },
                    { "Debit", "Debit" },
                    { "Credit", "Credit" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(
                    result.JournalEntries,
                    "Journal Entries",
                    columnMappings);
                var fileName = $"JournalEntries_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting journal entries Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region AR Aging Report

        [HttpGet]
        public ActionResult ARAging()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> GetARAgingReport(ARAgingFilterModel filter)
        {
            try
            {
                var result = await _reportService.GetARAgingReportAsync(filter);
                return Json(new
                {
                    success = true,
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
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting AR aging report", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportARAgingPdf(ARAgingFilterModel filter)
        {
            try
            {
                filter.PageNumber = 1;
                filter.PageSize = 10000;
                var result = await _reportService.GetARAgingReportAsync(filter);

                if (!result.ARAgingData.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "CustomerCode", "Customer Code" },
                    { "CustomerName", "Customer Name" },
                    { "OrganizationName", "Organization" },
                    { "ProjectName", "Project" },
                    { "CurrentAmount", "Current (0-30)" },
                    { "Days31_60", "31-60 Days" },
                    { "Days61_90", "61-90 Days" },
                    { "DaysOver90", "Over 90 Days" },
                    { "TotalAmount", "Total" },
                    { "TransactionCount", "Transactions" }
                };

                var pdfBytes = PdfExportHelper.ExportToPdf(
                    result.ARAgingData,
                    "AR Aging Report",
                    columnMappings);
                var fileName = $"ARAging_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting AR aging PDF", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<ActionResult> ExportARAgingExcel(ARAgingFilterModel filter)
        {
            try
            {
                filter.PageNumber = 1;
                filter.PageSize = 10000;
                var result = await _reportService.GetARAgingReportAsync(filter);

                if (!result.ARAgingData.Any())
                    return Json(new { success = false, message = "No data found" });

                var columnMappings = new Dictionary<string, string>
                {
                    { "CustomerCode", "Customer Code" },
                    { "CustomerName", "Customer Name" },
                    { "OrganizationName", "Organization" },
                    { "ProjectName", "Project" },
                    { "CurrentAmount", "Current (0-30)" },
                    { "Days31_60", "31-60 Days" },
                    { "Days61_90", "61-90 Days" },
                    { "DaysOver90", "Over 90 Days" },
                    { "TotalAmount", "Total" },
                    { "TransactionCount", "Transactions" }
                };

                var excelBytes = ExcelExportHelper.ExportToExcel(
                    result.ARAgingData,
                    "AR Aging Report",
                    columnMappings);
                var fileName = $"ARAging_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
            catch (Exception ex)
            {
                _logger.Error("Error exporting AR aging Excel", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion
    }
}