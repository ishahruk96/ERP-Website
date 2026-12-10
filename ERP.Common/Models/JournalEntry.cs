using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class JournalEntryModel
    {
        public long DetailID { get; set; }
        public long TransactionID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Description { get; set; }
        public string ReferenceNumber { get; set; }
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public string AccountCode { get; set; }
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public int AccountTypeID { get; set; }
        public string TypeName { get; set; }
        public string NormalBalance { get; set; }
        public int ProjectID { get; set; }
        public string ProjectName { get; set; }
        public int OrganizationID { get; set; }
        public string OrganizationName { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public DateTime CreatedDate { get; set; }
        public string EntryType { get; set; }
    }

   

    public class JournalEntryResponse
    {
        public List<JournalEntryModel> JournalEntries { get; set; }
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    }
}
