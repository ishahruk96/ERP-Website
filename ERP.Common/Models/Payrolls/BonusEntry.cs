using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("BonusEntries", Schema = "payroll")]
    public class BonusEntry
    {
        [Key]
        public int BonusId { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        public int PeriodId { get; set; }

        [Required]
        [StringLength(50)]
        public string BonusType { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

        [StringLength(255)]
        public string Description { get; set; }

        public bool IsApproved { get; set; } = false;

        public Guid? ApprovedBy { get; set; }

        public DateTime? ApprovedOn { get; set; }

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        // Navigation Properties
        [ForeignKey("EmployeeId")]
        public virtual Employee Employee { get; set; }

        [ForeignKey("PeriodId")]
        public virtual PayrollPeriod PayrollPeriod { get; set; }
    }

    public enum BonusType
    {
        Performance,
        Festival,
        SalesIncentive,
        Other
    }
}