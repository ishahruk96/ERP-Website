using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("RolePermissions", Schema = "security")]
    public class RolePermission
    {
        public int Id { get; set; }
        public Guid RoleId { get; set; }
        public int PermissionId { get; set; }
        public byte ScopeType { get; set; }   // 0=Global, 1=Project, 2=Org
        public string ScopeId { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? CreatedDate { get; set; }

       
        public string PermissionName { get; set; }
        public string RoleName { get; set; }
    }
}
