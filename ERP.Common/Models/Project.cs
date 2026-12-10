using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("Projects", Schema = "Account")]
    public class Project
    {
        [Key]
        public int ProjectID { get; set; }

        [Required]
        public int OrganizationID { get; set; }

        [Required, MaxLength(200)]
        public string Name { get; set; }

        public string Description { get; set; } = null;

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;

        [NotMapped]
        public string OrgName { get; set; } = null;
        // Navigation property
        public virtual Organization Organization { get; set; } = new Organization();
    }

}


 