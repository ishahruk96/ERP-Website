using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("TransactionDetails", Schema = "Account")]
    public class TransactionDetail
    {
        [Key]
        public long DetailID { get; set; }
        public long TransactionID { get; set; }
        public int AccountID { get; set; }
        public int GroupID { get; set; }
        public decimal Debit { get; set; } = 0;
        public decimal Credit { get; set; } = 0;
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public bool IsDeleted { get; set; } = false;
        public string AccountName { get; set; } = null;

        //public Transaction Transaction { get; set; }
        //public Account Account { get; set; }
        public int HeadID { get; set; } = 0;
        public string HeadName { get; set; } = null;
        public int AccountTypeID { get; set; } = 0;
        public string TypeName { get; set; } = null;
    }
}
