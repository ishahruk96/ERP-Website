using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("OvertimeEntries", Schema = "payroll")]
    public class OvertimeEntry
    {
        [Key]
        public int OvertimeId { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        public int PeriodId { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal OvertimeHours { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal OvertimeRate { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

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
}