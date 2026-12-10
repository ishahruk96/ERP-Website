using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("SalaryPayments", Schema = "payroll")]
    public class SalaryPayment
    {
        [Key]
        public int PaymentId { get; set; }

        [Required]
        public int PayrollId { get; set; }

        [Required]
        [StringLength(20)]
        public string PaymentMethod { get; set; } // Bank, Cash, Mobile

        [Required]
        public DateTime PaymentDate { get; set; }

        [StringLength(100)]
        public string PaymentReference { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

        [StringLength(20)]
        public string Status { get; set; } = "Pending";

        public long? TransactionId { get; set; }

        public Guid? ApprovedBy { get; set; }

        public DateTime? ApprovedOn { get; set; }

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        // Added by script 04
        /// <summary>Cash / bank account the salary was paid from (credited by the payment journal).</summary>
        public int? PaymentAccountID { get; set; }
        public string BatchReference { get; set; }
        public Guid? CancelledBy { get; set; }
        public DateTime? CancelledOn { get; set; }
        public string CancelReason { get; set; }

        // Navigation Properties
        [ForeignKey("PayrollId")]
        public virtual Payroll Payroll { get; set; }

        [ForeignKey("TransactionId")]
        public virtual Transaction Transaction { get; set; }
    }

    public enum PaymentMethod
    {
        Bank,
        Cash,
        Mobile
    }

    public enum PaymentStatus
    {
        Pending,
        Paid,
        Failed
    }
}