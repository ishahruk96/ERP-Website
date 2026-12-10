using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("PayrollPeriods", Schema = "payroll")]
    public class PayrollPeriod
    {
        [Key]
        public int PeriodId { get; set; }

        [Required]
        [StringLength(50)]
        public string Name { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        [StringLength(20)]
        public string Status { get; set; } = "Draft";

        public bool IsLocked { get; set; } = false;

        public Guid? CreatedBy { get; set; }

        public DateTime? CreatedOn { get; set; } = DateTime.Now;

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        // Navigation Properties
        public virtual ICollection<Payroll> Payrolls { get; set; }
    }

    public enum PayrollPeriodStatus
    {
        Draft,
        Generated,
        Reviewed,
        Approved,
        Paid
    }
}