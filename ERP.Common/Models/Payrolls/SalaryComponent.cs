using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ERP.Common.Models
{
    [Table("SalaryComponents", Schema = "payroll")]
    public class SalaryComponent
    {
        [Key]
        public int ComponentId { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; }

        [Required]
        [StringLength(10)]
        public string ComponentType { get; set; } // Earning, Deduction

        public bool IsFixed { get; set; } = true;

        public bool IsTaxable { get; set; } = false;

        public int? AccountHeadId { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime? CreatedDate { get; set; } = DateTime.Now;

        public Guid? CreatedBy { get; set; }

        public DateTime? UpdatedDate { get; set; }

        public Guid? UpdatedBy { get; set; }

        // Navigation Properties
        [ForeignKey("AccountHeadId")]
        public virtual AccountHead AccountHead { get; set; }
    }

    public enum ComponentTypeEnum
    {
        Earning,
        Deduction
    }
}