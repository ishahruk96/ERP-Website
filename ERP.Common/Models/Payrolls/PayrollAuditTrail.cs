using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("PayrollAuditTrail", Schema = "payroll")]
    public class PayrollAuditTrail
    {
        [Key]
        public int AuditId { get; set; }

        [Required]
        public int PayrollId { get; set; }

        [Required]
        [StringLength(50)]
        public string Action { get; set; }

        [StringLength(20)]
        public string FromStatus { get; set; }

        [StringLength(20)]
        public string ToStatus { get; set; }

        [Required]
        public Guid PerformedBy { get; set; }

        public DateTime? PerformedOn { get; set; } = DateTime.Now;

        [StringLength(500)]
        public string Remarks { get; set; }

        [StringLength(50)]
        public string IPAddress { get; set; }

        [StringLength(255)]
        public string UserAgent { get; set; }

        // Navigation Properties
        [ForeignKey("PayrollId")]
        public virtual Payroll Payroll { get; set; }
    }

    public enum AuditAction
    {
        Created,
        Generated,
        Reviewed,
        Approved,
        Paid,
        Rejected,
        Modified,
        Deleted
    }
}