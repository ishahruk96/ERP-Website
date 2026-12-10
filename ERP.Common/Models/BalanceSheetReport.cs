using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    // Models/BalanceSheetReport.cs
    public class BalanceSheetReport
    {
        public string Report { get; set; } = "Report Filter";
        public string Description { get; set; } = "Description";
        public string Company { get; set; }
        public string Project { get; set; }
        public string SiteFilter { get; set; }
        public string DateRange { get; set; }
        public List<AccountBalance> AccountBalances { get; set; } = new List<AccountBalance>();
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public string TotalBalanceDescription { get; set; } = "Total Balance (Total Balance): Total $1,000";
    }

    public class AccountBalance
    {
        public string AccountName { get; set; }
        public decimal DebitBalance { get; set; }
        public decimal CreditBalance { get; set; }
        public decimal NetBalance { get; set; }
        public string Category { get; set; }
    }


    // Models/BalanceSheetViewModel.cs
    public class BalanceSheetViewModel
    {
        public ReportFilter Filter { get; set; } = new ReportFilter();
        public List<Project> Projects { get; set; } = new List<Project>();
        public List<Organization> Organizations { get; set; } = new List<Organization>();
        public BalanceSheetReport Report { get; set; }
    }
}
