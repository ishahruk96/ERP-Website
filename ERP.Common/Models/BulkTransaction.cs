// ERP.Common/Models/BulkTransaction.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("BulkTransactions", Schema = "Account")]
    public class BulkTransaction
    {
        [Key]
        public long BulkTransactionID { get; set; }
        public Guid BatchReference { get; set; }
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Description { get; set; }
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public string Status { get; set; } // Draft, Processing, Completed, Failed
        public string ErrorLog { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
    }

    [Table("BulkTransactionDetails", Schema = "Account")]
    public class BulkTransactionDetail
    {
        [Key]
        public long BulkDetailID { get; set; }
        public long BulkTransactionID { get; set; }
        public int GroupID { get; set; }
        public string AccountName { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string Status { get; set; } // Pending, Success, Failed
        public string ErrorMessage { get; set; }
        public long? TransactionID { get; set; } // Reference to created transaction
    }
}