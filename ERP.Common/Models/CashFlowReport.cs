using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    // Models/CashFlowReport.cs
    public class CashFlowReport
    {
        public string Report { get; set; }
        public string Filters { get; set; }
        public string Project { get; set; }
        public string Company { get; set; }

        public CashFlowOperating OperatingActivities { get; set; }
        public CashFlowInvesting InvestingActivities { get; set; }
        public CashFlowFinancing FinancingActivities { get; set; }
        public CashFlowSummary Summary { get; set; }
    }

    public class CashFlowOperating
    {
        public decimal NetIncome { get; set; }
        public decimal DepreciationExpense { get; set; }
        public decimal DecreaseInAccountsReceivable { get; set; }
        public decimal DecreaseInInventory { get; set; }
        public decimal IncreaseInAccountsPayable { get; set; }
        public decimal NetCashFromOperating { get; set; }
    }

    public class CashFlowInvesting
    {
        public decimal PurchaseOfEquipment { get; set; }
        public decimal PurchaseOfFixedAssets { get; set; }
        public decimal NetCashFromInvesting { get; set; }
    }

    public class CashFlowFinancing
    {
        public decimal ProceedsFromLongTermDebt { get; set; }
        public decimal LoanRepayments { get; set; }
        public decimal DividendPaid { get; set; }
        public decimal NetCashFromFinancing { get; set; }
    }

    public class CashFlowSummary
    {
        public decimal NetChangeInCash { get; set; }
        public decimal CashAtBeginning { get; set; }
        public decimal CashAtEnding { get; set; }
    }

    // Models/CashFlowFilter.cs
   

    // View Model
    public class CashFlowViewModel
    {
        public ReportFilter Filter { get; set; }
        public IEnumerable<Project> Projects { get; set; }
        public IEnumerable<Organization> Organizations { get; set; }
    }

    /// <summary>
    ///  updated cash flow
    /// </summary>
    public class CashFlowAll
    {
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public DateTime TransactionDate { get; set; }
        public int HeadID { get; set; }          // HeadID
        public string HeadName { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string CashFlowCategory { get; set; } = string.Empty;
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal NetAmount { get; set; }
    }

    public class CashFlowHeadSummary
    {
        public int HeadID { get; set; }
        public string HeadName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class CashFlowCategorySummary
    {
        public string CashFlowCategory { get; set; } = string.Empty;
        public List<CashFlowHeadSummary> Heads { get; set; } 
        public decimal TotalAmount { get; set; }
    }

}
