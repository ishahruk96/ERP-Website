using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("Payrolls", Schema = "payroll")]
    public class Payroll
    {
        [Key]
        public int PayrollId { get; set; }

        [Required]
        public int PeriodId { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrossSalary { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalDeduction { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal NetSalary { get; set; } = 0;

        [StringLength(20)]
        public string Status { get; set; } = "Draft";

        public DateTime? GeneratedOn { get; set; }

        public Guid? ApprovedBy { get; set; }

        public DateTime? ApprovedOn { get; set; }

        public Guid? ReviewedBy { get; set; }

        public DateTime? ReviewedOn { get; set; }

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        /// <summary>Accrual journal (Account.Transactions) posted when the payroll was approved.</summary>
        public long? TransactionId { get; set; }

        // Added by script 04 (salary payment cycle)
        /// <summary>Sum of non-cancelled salary payments.</summary>
        public decimal PaidAmount { get; set; }
        public Guid? SubmittedBy { get; set; }
        public DateTime? SubmittedOn { get; set; }
        public Guid? RejectedBy { get; set; }
        public DateTime? RejectedOn { get; set; }
        public string RejectionReason { get; set; }

        [NotMapped]
        public decimal RemainingAmount { get { return NetSalary - PaidAmount; } }
        [NotMapped]
        public string StatusLabel { get { return PayrollStatuses.Label(Status); } }
        [NotMapped]
        public DateTime? PeriodStart { get; set; }
        [NotMapped]
        public DateTime? PeriodEnd { get; set; }

        [NotMapped]
        public string EmployeeName { get; set; }
        [NotMapped]
        public string EmployeeCode { get; set; }
        [NotMapped]
        public string DepartmentName { get; set; }
        [NotMapped]
        public string DesignationName { get; set; }
        [NotMapped]
        public string PeriodName { get; set; }

        // Navigation Properties
        [ForeignKey("PeriodId")]
        public virtual PayrollPeriod PayrollPeriod { get; set; }

      //  [ForeignKey("EmployeeId")]
     //   public virtual Employee Employee { get; set; }

        public virtual ICollection<PayrollDetail> PayrollDetails { get; set; }

        public virtual ICollection<SalaryPayment> SalaryPayments { get; set; }

        public virtual ICollection<PayrollAuditTrail> AuditTrails { get; set; }
    }

    public enum PayrollStatus
    {
        Draft,
        Generated,
        Reviewed,
        Approved,
        Paid
    }
}