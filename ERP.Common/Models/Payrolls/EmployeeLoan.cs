using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("EmployeeLoans", Schema = "payroll")]
    public class EmployeeLoan
    {
        [Key]
        public int LoanId { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        [StringLength(10)]
        public string Type { get; set; } // Loan, Advance

        [Column(TypeName = "decimal(18,2)")]
        public decimal PrincipalAmount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MonthlyInstallment { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal RemainingBalance { get; set; } = 0;

        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? InterestRate { get; set; } = 0;

        [StringLength(20)]
        public string Status { get; set; } = "Active";

        public Guid? ApprovedBy { get; set; }

        public DateTime? ApprovedOn { get; set; }

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        // Added by script 04
        public long? DisbursementTransactionId { get; set; }
        public DateTime? DisbursedOn { get; set; }
        /// <summary>Cash / bank account the loan was paid out from.</summary>
        public int? PaymentAccountID { get; set; }
        public string RejectionReason { get; set; }

        // display
        [NotMapped]
        public string EmployeeName { get; set; }
        [NotMapped]
        public string EmployeeCode { get; set; }
        [NotMapped]
        public decimal RecoveredAmount { get; set; }

        // Navigation Properties
        [ForeignKey("EmployeeId")]
        public virtual Employee Employee { get; set; }
    }

    public enum LoanType
    {
        Loan,
        Advance
    }

    public enum LoanStatus
    {
        Active,
        Closed,
        Pending,
        Rejected
    }
}