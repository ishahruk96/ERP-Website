// ERP.Common/Models/BulkImportRow.cs
using System;

namespace ERP.Common.Models
{
    public class BulkImportRow
    {
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public string AccountName { get; set; }
        public decimal? Debit { get; set; }
        public decimal? Credit { get; set; }
        public int? GroupID { get; set; }
        public string ReferenceNumber { get; set; }
        public string Description { get; set; }
        public DateTime? TransactionDate { get; set; }
        public Guid? CreatedBy { get; set; }
    }
}