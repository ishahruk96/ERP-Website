using ERP.Common.Models.ViewModels;
using ERP.Common.Security;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class DashboardService : IDashboardService
    {
        private static readonly string[] AdminRoles = { "SuperAdmin", "OrgAdmin" };
        private readonly IDashboardRepository _repo;

        public DashboardService(IDashboardRepository repo)
        {
            _repo = repo;
        }

        public async Task<DashboardSummary> GetSummaryAsync(string userName, string roleName, int trendMonths = 12)
        {
            var s = await _repo.GetSummaryAsync(trendMonths);
            s.UserName = userName;
            s.RoleName = roleName;
            ApplyRoleVisibility(s, roleName);
            s.Alerts = BuildAlerts(s, IsAdmin(roleName));
            s.QuickActions = BuildQuickActions(s, IsAdmin(roleName));
            if (!s.ShowSales && ErpRoles.IsInGroup(roleName, ErpRoles.SalesEntry))
            {
                // Sales data-entry role without sales figures (User, D1): only the documents it may create
                s.QuickActions.Add(Action("New Quotation", "fa-file-lines", "/Sales/DocumentForm?type=quotation", "blue"));
                s.QuickActions.Add(Action("New Sales Order", "fa-bag-shopping", "/Sales/DocumentForm?type=order", "green"));
                s.QuickActions.Add(Action("Customers", "fa-user", "/Sales/Customers", "indigo"));
            }
            if (ErpRoles.IsReadOnly(roleName))   // read-only role: no "New ..." / "Receive Payment" shortcuts
                s.QuickActions = s.QuickActions.Where(q => !q.Title.StartsWith("New ") && q.Title != "Receive Payment").ToList();
            return s;
        }

        /// <summary>
        /// Server-side data visibility (used by the dashboard page and /api/dashboard/summary alike): finance and
        /// journal figures only for AccountingView roles, HR figures only for HRView roles, payroll / salary
        /// figures only for SalaryView roles, sales / receivable figures only for SalesFinance roles.
        /// Previously every signed-in role received all figures.
        /// </summary>
        private static void ApplyRoleVisibility(DashboardSummary s, string roleName)
        {
            s.ShowFinance = ErpRoles.IsInGroup(roleName, ErpRoles.DashboardFinance);
            s.ShowHR = ErpRoles.IsInGroup(roleName, ErpRoles.HRView);
            s.ShowPayroll = ErpRoles.IsInGroup(roleName, ErpRoles.SalaryView);
            s.ShowSales = ErpRoles.IsInGroup(roleName, ErpRoles.SalesFinance);

            if (!s.ShowFinance)
            {
                s.Finance = null;
                s.Journals = null;
                s.FinanceTrend = new List<MonthlyFinanceRow>();
                s.ExpenseBreakdown = new List<NameValueRow>();
                s.RecentJournals = new List<RecentJournalRow>();
            }
            if (!s.ShowHR)
                s.HR = null;
            if (!s.ShowPayroll)
                s.Payroll = null;
            if (!s.ShowSales)
            {
                s.SalesEnabled = false;   // alerts, quick actions and the page treat the section as absent
                s.Sales = null;
                s.SalesTrend = new List<MonthlySalesRow>();
                s.TopCustomers = new List<NameValueRow>();
                s.ReceivableAging = new List<NameValueRow>();
                s.RecentInvoices = new List<RecentInvoiceRow>();
            }
        }

        private static bool IsAdmin(string role)
        {
            return AdminRoles.Contains(role ?? "", StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Actionable items, most severe first.</summary>
        private static List<AlertViewModel> BuildAlerts(DashboardSummary s, bool admin)
        {
            var a = new List<AlertViewModel>();

            if (s.Finance != null && s.Finance.CashAndBank < 0)
                a.Add(Alert("danger", "Negative cash / bank balance", $"Cash and bank accounts total {s.Finance.CashAndBank:N2}.", "/Report/TrialBalance", "fa-triangle-exclamation"));

            if (s.SalesEnabled && s.Sales.OverdueInvoices > 0)
                a.Add(Alert("danger", "Overdue invoices", $"{s.Sales.OverdueInvoices} invoice(s) overdue, {s.Sales.OverdueReceivable:N2} outstanding.", "/Sales/Invoices?status=Overdue", "fa-file-invoice-dollar"));

            if (s.SalesEnabled && s.Sales.CustomersOverCreditLimit > 0)
                a.Add(Alert("warning", "Credit limit exceeded", $"{s.Sales.CustomersOverCreditLimit} customer(s) are above their credit limit.", "/Sales/Customers", "fa-user-lock"));

            if (admin && s.Journals != null && s.Journals.UnconfiguredPostingKeys > 0)
                a.Add(Alert("warning", "Posting setup incomplete", $"{s.Journals.UnconfiguredPostingKeys} default posting account(s) are not configured; payroll and sales posting will be blocked.", "/Account/PostingSetup", "fa-sliders"));

            if (s.Journals != null && s.Journals.PendingApproval > 0)
                a.Add(Alert("warning", "Journals pending approval", $"{s.Journals.PendingApproval} transaction(s) are waiting for approval.", "/Transaction/Approvals", "fa-clock"));

            if (s.Payroll != null && s.Payroll.AwaitingApproval > 0)
                a.Add(Alert("warning", "Payroll awaiting review / approval", $"{s.Payroll.AwaitingApproval} payroll(s) are generated but not approved.", "/Payroll/Periods", "fa-money-check-dollar"));

            if (s.Payroll != null && s.Payroll.ApprovedUnpaid > 0)
                a.Add(Alert("info", "Salaries to pay", $"{s.Payroll.ApprovedUnpaid} approved payroll(s), net {s.Payroll.ApprovedUnpaidAmount:N2}, are not paid yet.", "/Payroll/Periods", "fa-credit-card"));

            if (s.HR != null && s.HR.PendingLeaveRequests > 0)
                a.Add(Alert("info", "Leave requests", $"{s.HR.PendingLeaveRequests} leave request(s) are waiting for a decision.", "/hr/LeaveRequestList", "fa-calendar-minus"));

            if (s.SalesEnabled && s.Sales.DraftInvoices > 0)
                a.Add(Alert("info", "Draft invoices", $"{s.Sales.DraftInvoices} invoice(s) are saved but not posted to the ledger.", "/Sales/Invoices?status=Draft", "fa-file-pen"));

            if (s.Journals != null && s.Journals.Rejected > 0)
                a.Add(Alert("info", "Rejected journals", $"{s.Journals.Rejected} rejected transaction(s) need correction or deletion.", "/Transaction/Index", "fa-ban"));

            if (s.HR != null && s.HR.ActiveEmployees > 0 && s.HR.AttendanceMarkedToday == 0)
                a.Add(Alert("info", "Attendance not marked", "No attendance has been recorded for today.", "/hr/Attendance", "fa-user-clock"));

            return a;
        }

        private static AlertViewModel Alert(string type, string title, string message, string url, string icon)
        {
            return new AlertViewModel { Type = type, Title = title, Message = message, Url = url, Icon = icon };
        }

        private static List<QuickActionViewModel> BuildQuickActions(DashboardSummary s, bool admin)
        {
            var q = new List<QuickActionViewModel>();
            if (s.ShowFinance)
            {
                q.Add(Action("New Journal", "fa-plus-circle", "/Transaction/Create", "blue"));
                q.Add(Action("Approvals", "fa-check-double", "/Transaction/Approvals", "indigo"));
            }
            if (s.SalesEnabled)
            {
                q.Add(Action("New Invoice", "fa-file-invoice-dollar", "/Sales/DocumentForm?type=invoice", "green"));
                q.Add(Action("Receive Payment", "fa-money-bill-wave", "/Sales/Payments", "green"));
                q.Add(Action("New Sales Order", "fa-bag-shopping", "/Sales/DocumentForm?type=order", "blue"));
            }
            if (s.ShowHR)
            {
                q.Add(Action("Leave Requests", "fa-calendar-minus", "/hr/LeaveRequestList", "yellow"));
                q.Add(Action("Attendance", "fa-user-clock", "/hr/Attendance", "yellow"));
            }
            if (s.ShowPayroll)
                q.Add(Action("Payroll", "fa-money-check-dollar", "/Payroll/Periods", "purple"));
            if (s.ShowFinance)
            {
                q.Add(Action("Income Statement", "fa-chart-line", "/Report/IncomeStatement", "indigo"));
                q.Add(Action("Balance Sheet", "fa-scale-balanced", "/Report/BalanceSheet", "purple"));
            }
            if (admin)
                q.Add(Action("Posting Setup", "fa-sliders", "/Account/PostingSetup", "gray"));
            return q;
        }

        private static QuickActionViewModel Action(string title, string icon, string url, string color)
        {
            return new QuickActionViewModel { Title = title, Icon = icon, Url = url, Color = color };
        }
    }
}
