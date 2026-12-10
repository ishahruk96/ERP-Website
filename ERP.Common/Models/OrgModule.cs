using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("OrgModules", Schema = "security")]
    public class OrgModule
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public int ModuleId { get; set; }
        public bool IsEnabled { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? CreatedDate { get; set; }

        public string OrganizationName { get; set; }
        public string ModuleName { get; set; }
    }
}
