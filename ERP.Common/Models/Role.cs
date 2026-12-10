using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("aspnet_Roles", Schema = "security")]
    public class Role
    {
        public Guid ApplicationId { get; set; }

        [Key]
        public Guid RoleId { get; set; }
        public string RoleName { get; set; }
        public string LoweredRoleName { get; set; }
        public string Description { get; set; }
    }

    public enum RoleName
    {
        User,
        OrgAdmin,
        SuperAdmin
    }


    public enum ResourceType
    {
        Product,
        Store,
        Category,
        Brand
    }


}
