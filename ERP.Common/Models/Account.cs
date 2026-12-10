using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("Accounts", Schema = "Account")]
    public class Account
    {
        [Key]
        public int AccountID { get; set; }
        public int HeadID { get; set; }
        public int CompanyId { get; set; }
        public int ProjectId { get; set; }
        public string AccountName { get; set; }
        public string AccountCode { get; set; }
        public string Description { get; set; } 
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;

        public string HeadName { get; set; }
        public string OrganizationName { get; set; }
        public string ProjectName { get; set; }
        public string TypeName { get; set; }
        public int AccountTypeID { get; set; }


        //public AccountHead AccountHead { get; set; }
        //public ICollection<TransactionDetail> TransactionDetails { get; set; }
    }

}


 