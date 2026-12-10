// ERP.Common/Models/AccountingEntry.cs
using System;
using System.Collections.Generic;

namespace ERP.Common.Models
{
    public class AccountingEntry
    {
        public int HeadId { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string Description { get; set; }
        public string Reference { get; set; }
    }

    public class AccountingTransaction
    {
        public int OrganizationId { get; set; }
        public int ProjectId { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Description { get; set; }
        public string ReferenceNumber { get; set; }
        public List<AccountingEntry> Entries { get; set; } = new List<AccountingEntry>();
        public string Status { get; set; }
    }
}