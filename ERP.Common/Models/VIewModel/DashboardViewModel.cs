// ERP.Common/ViewModels/DashboardViewModel.cs
using ERP.Common.Models;
using System;
using System.Collections.Generic;

namespace ERP.Common.Models.ViewModels
{
    public class DashboardViewModel
    {
        public string UserName { get; set; }
        public string RoleName { get; set; }
        public DateTime CurrentDate { get; set; }
    }

    public class DashboardStatsViewModel
    {
        // Financial Summary
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal TotalEquity { get; set; }
        public decimal MonthlyRevenue { get; set; }
        public decimal MonthlyExpense { get; set; }
        public decimal MonthlyNetIncome { get; set; }

        // Transaction Summary
        public int TotalTransactions { get; set; }
        public List<Transaction> RecentTransactions { get; set; } = new List<Transaction>();

        // Account Summary
        public int TotalAccounts { get; set; }
        public int TotalOrganizations { get; set; }
        public int TotalProjects { get; set; }

        // Cash Flow
        public decimal CashAtBeginning { get; set; }
        public decimal CashAtEnd { get; set; }
        public decimal NetCashChange { get; set; }
    }

    public class MonthlyFinancialChartViewModel
    {
        public List<string> Labels { get; set; }
        public List<decimal> RevenueData { get; set; }
        public List<decimal> ExpenseData { get; set; }
        public List<decimal> NetIncomeData { get; set; }
    }

    public class ExpenseBreakdownItem
    {
        public string AccountHead { get; set; }
        public decimal Amount { get; set; }
        public decimal Percentage { get; set; }
    }

    public class HRPayrollStatsViewModel
    {
        public int TotalEmployees { get; set; }
        public int TotalDepartments { get; set; }
        public int TotalPayrollPeriods { get; set; }
        public PayrollPeriod LatestPeriod { get; set; }
        public decimal LatestPeriodTotalGross { get; set; }
        public decimal LatestPeriodTotalNet { get; set; }
        public int LatestPeriodEmployeeCount { get; set; }
    }

    public class QuickActionViewModel
    {
        public string Title { get; set; }
        public string Icon { get; set; }
        public string Url { get; set; }
        public string Color { get; set; }
        public string RequiredRole { get; set; }
    }

    public class AlertViewModel
    {
        public string Type { get; set; } // success, warning, danger, info
        public string Title { get; set; }
        public string Message { get; set; }
        public string Url { get; set; }
        public string Icon { get; set; }
    }

    #region Main dashboard (one call, all modules)

    public class DashboardSummary
    {
        public DateTime GeneratedAt { get; set; }
        public string UserName { get; set; }
        public string RoleName { get; set; }
        public bool SalesEnabled { get; set; }
        /// <summary>Sections the signed-in role may see (Phase 3). Hidden sections are returned as null / empty.</summary>
        public bool ShowFinance { get; set; } = true;
        public bool ShowHR { get; set; } = true;
        public bool ShowPayroll { get; set; } = true;
        public bool ShowSales { get; set; } = true;

        public FinanceKpis Finance { get; set; } = new FinanceKpis();
        public SalesKpis Sales { get; set; } = new SalesKpis();
        public HrKpis HR { get; set; } = new HrKpis();
        public PayrollKpis Payroll { get; set; } = new PayrollKpis();
        public JournalKpis Journals { get; set; } = new JournalKpis();

        public List<MonthlyFinanceRow> FinanceTrend { get; set; } = new List<MonthlyFinanceRow>();
        public List<MonthlySalesRow> SalesTrend { get; set; } = new List<MonthlySalesRow>();
        public List<NameValueRow> ExpenseBreakdown { get; set; } = new List<NameValueRow>();
        public List<NameValueRow> TopCustomers { get; set; } = new List<NameValueRow>();
        public List<NameValueRow> ReceivableAging { get; set; } = new List<NameValueRow>();
        public List<RecentJournalRow> RecentJournals { get; set; } = new List<RecentJournalRow>();
        public List<RecentInvoiceRow> RecentInvoices { get; set; } = new List<RecentInvoiceRow>();

        public List<AlertViewModel> Alerts { get; set; } = new List<AlertViewModel>();
        public List<QuickActionViewModel> QuickActions { get; set; } = new List<QuickActionViewModel>();
    }

    public class FinanceKpis
    {
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal TotalEquity { get; set; }          // includes retained earnings (revenue - expense to date)
        public decimal CashAndBank { get; set; }
        public decimal RevenueThisMonth { get; set; }
        public decimal ExpenseThisMonth { get; set; }
        public decimal RevenueLastMonth { get; set; }
        public decimal ExpenseLastMonth { get; set; }
        public decimal RevenueYtd { get; set; }
        public decimal ExpenseYtd { get; set; }
        public decimal NetIncomeThisMonth { get { return RevenueThisMonth - ExpenseThisMonth; } }
        public decimal NetIncomeLastMonth { get { return RevenueLastMonth - ExpenseLastMonth; } }
        public decimal NetIncomeYtd { get { return RevenueYtd - ExpenseYtd; } }
    }

    public class SalesKpis
    {
        public decimal SalesThisMonth { get; set; }
        public decimal SalesLastMonth { get; set; }
        public decimal ReceiptsThisMonth { get; set; }
        public decimal TotalReceivable { get; set; }
        public decimal OverdueReceivable { get; set; }
        public int OverdueInvoices { get; set; }
        public int DraftInvoices { get; set; }
        public int OpenOrders { get; set; }
        public int OpenQuotations { get; set; }
        public int ActiveCustomers { get; set; }
        public int CustomersOverCreditLimit { get; set; }
    }

    public class HrKpis
    {
        public int ActiveEmployees { get; set; }
        public int Departments { get; set; }
        public int NewHiresThisMonth { get; set; }
        public int PendingLeaveRequests { get; set; }
        public int OnLeaveToday { get; set; }
        public int PresentToday { get; set; }
        public int AbsentToday { get; set; }
        public int AttendanceMarkedToday { get; set; }
    }

    public class PayrollKpis
    {
        public string LatestPeriodName { get; set; }
        public string LatestPeriodStatus { get; set; }
        public int LatestPeriodEmployees { get; set; }
        public decimal LatestPeriodGross { get; set; }
        public decimal LatestPeriodNet { get; set; }
        /// <summary>PendingReview + PendingApproval.</summary>
        public int AwaitingApproval { get; set; }
        public int PendingReview { get; set; }
        public int PendingApproval { get; set; }
        /// <summary>Approved + PartiallyPaid payrolls with an amount still to pay.</summary>
        public int ApprovedUnpaid { get; set; }
        public int PartiallyPaid { get; set; }
        /// <summary>SUM(NetSalary - PaidAmount) of those payrolls.</summary>
        public decimal ApprovedUnpaidAmount { get; set; }
    }

    public class JournalKpis
    {
        public int PostedThisMonth { get; set; }
        public int PendingApproval { get; set; }
        public int Drafts { get; set; }
        public int Rejected { get; set; }
        public int AdjustmentsThisMonth { get; set; }
        public int UnconfiguredPostingKeys { get; set; }
    }

    public class MonthlyFinanceRow
    {
        public string Month { get; set; }       // yyyy-MM
        public decimal Revenue { get; set; }
        public decimal Expense { get; set; }
        public decimal NetIncome { get { return Revenue - Expense; } }
    }

    public class MonthlySalesRow
    {
        public string Month { get; set; }       // yyyy-MM
        public decimal Sales { get; set; }
        public decimal Receipts { get; set; }
    }

    public class NameValueRow
    {
        public string Name { get; set; }
        public decimal Value { get; set; }
    }

    public class RecentJournalRow
    {
        public long TransactionID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string ReferenceNumber { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public decimal Amount { get; set; }
    }

    public class RecentInvoiceRow
    {
        public int InvoiceID { get; set; }
        public string InvoiceNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public DateTime DueDate { get; set; }
        public string CustomerName { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public string Status { get; set; }
    }

    #endregion
}