using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    // Models/GeneralLedgerRow.cs
    public class GeneralLedgerRow
    {
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public int HeadID { get; set; }
        public string HeadName { get; set; }

        public long TransactionID { get; set; }
        public long DetailID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string ReferenceNumber { get; set; }
        public string TransactionDescription { get; set; }

        public decimal Debit { get; set; }
        public decimal Credit { get; set; }

        public decimal OpeningBalance { get; set; }
        public decimal RunningBalance { get; set; }
    }

    // DTO for the API response grouped by account
    public class GeneralLedgerAccountGroup
    {
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        public List<GeneralLedgerRow> Transactions { get; set; } = new List<GeneralLedgerRow>();
    }

    // Filter Model
    public class GLFilterModel
    {
        public int? OrganizationID { get; set; }
        public int? ProjectID { get; set; }
        public int? AccountTypeID { get; set; }
        public int? HeadID { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    // GL Item Model
    public class GLItemModel
    {
        public DateTime TransactionDate { get; set; }
        public string ReferenceNumber { get; set; }
        public string Description { get; set; }
        public string HeadName { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }

    // Account Group Model
    public class GLAccountGroupModel
    {
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public string AccountCode { get; set; }
        public string HeadName { get; set; }
        public string TypeName { get; set; }
        public string NormalBalance { get; set; }
        public decimal FinalBalance { get; set; }
        public List<GLItemModel> Transactions { get; set; }
    }

    public class PaginationInfo
    {
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
        public bool HasPrevious => PageNumber > 1;
        public bool HasNext => PageNumber < TotalPages;
    }

    // Response Model
    public class GLReportResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<GLAccountGroupModel> Data { get; set; }
        public PaginationInfo Pagination { get; set; }
        public DateTime GeneratedOn { get; set; }
    }

    // Additional Models for Filter Data
    public class GLFilterData
    {
        public List<DropdownItem> Organizations { get; set; } = new List<DropdownItem>();
        public List<DropdownItem> Projects { get; set; } = new List<DropdownItem>();
        public List<DropdownItem> AccountTypes { get; set; } = new List<DropdownItem>();
        public List<DropdownItem> AccountHeads { get; set; } = new List<DropdownItem>();
    }

    public class DropdownItem
    {
        public int Value { get; set; }
        public string Text { get; set; }
    }
}
