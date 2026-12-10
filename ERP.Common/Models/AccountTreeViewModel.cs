using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class AccountView
    {
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public string Description { get; set; }
        public int AccountTypeID { get; set; }
        public int? ParentHeadID { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedDate { get; set; }
        public string AccountTypeName { get; set; }
    }
    public class AccountTreeDto
    {
        public int AccountTypeID { get; set; }
        public string AccountTypeName { get; set; }
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public string AccountCode { get; set; }
    }

    public class AccountTreeViewModel
    {
        public int AccountTypeID { get; set; }
        public string AccountTypeName { get; set; }
        public List<HeadViewModel> Heads { get; set; }
    }

    public class HeadViewModel
    {
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public List<AccountViewModel> Accounts { get; set; } 
    }

    public class AccountViewModel
    {
        public int AccountID { get; set; }
        public string AccountName { get; set; }
        public string AccountCode { get; set; }
    }

}
