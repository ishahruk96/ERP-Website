using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("EmployeeSalaryStructures", Schema = "payroll")]
    public class EmployeeSalaryStructure
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        public int ComponentId { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Required]
        public DateTime EffectiveFrom { get; set; }

        public DateTime? EffectiveTo { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        [NotMapped]
        public string ComponentType { get; set; }
        [NotMapped]
        public string ComponentName { get; set; }
        [NotMapped]
        public bool IsTaxable { get; set; } = false;

        // Navigation Properties
        [ForeignKey("EmployeeId")]
        public virtual Employee Employee { get; set; }

       // [ForeignKey("ComponentId")]
       // public virtual SalaryComponent SalaryComponent { get; set; }
    }
}