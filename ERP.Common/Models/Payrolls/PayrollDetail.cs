using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("PayrollDetails", Schema = "payroll")]
    public class PayrollDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PayrollId { get; set; }

        [Required]
        public int ComponentId { get; set; }

        [Required]
        [StringLength(10)]
        public string ComponentType { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; } = 0;

        public bool IsManual { get; set; } = false;

        [StringLength(100)]
        public string Reference { get; set; }

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        /// <summary>Component name loaded by the repository (c.Name AS ComponentName). Views must use this:
        /// the SalaryComponent navigation is never populated by Dapper, and Razor 3 can not parse "?." in
        /// an implicit expression (it printed the text "?.Name").</summary>
        [NotMapped]
        public string ComponentName { get; set; }

        [NotMapped]
        public bool IsTaxable { get; set; }

        // Navigation Properties
        [ForeignKey("PayrollId")]
        public virtual Payroll Payroll { get; set; }

        [ForeignKey("ComponentId")]
        public virtual SalaryComponent SalaryComponent { get; set; }
    }
}