using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class FinancialReportItem
    {
        public string Category { get; set; } // e.g. "Revenue", "Expense"
        public string AccountHead { get; set; }
        public decimal Amount { get; set; }
    }
    public class IncomeSummaryViewModel
    {
        public decimal TotalRevenue { get; set; }
        public decimal TotalExpense { get; set; }
        public decimal NetIncome => TotalRevenue - TotalExpense;
    }
    //public class BalanceSheetViewModel
    //{
    //    public string Category { get; set; }  // Asset / Liability / Equity
    //    public string AccountName { get; set; }
    //    public decimal Amount { get; set; }
    //}
    public class BalanceSummaryViewModel
    {
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal TotalEquity { get; set; }
    }

    public class CashFlowItem
    {
        public string Section { get; set; }            // e.g. Operating, Investing, Financing
        public string Item { get; set; }               // e.g. Net Income, Purchase of Equipment
        public decimal Amount { get; set; }            // e.g. 15000 or -2000
        public string DisplayColor => Amount >= 0 ? "green" : "red";
    }
}
