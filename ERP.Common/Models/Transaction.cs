using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("Transactions", Schema = "Account")]
    public class Transaction
    {
        [Key]
        public long TransactionID { get; set; }
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Description { get; set; }
        public string ReferenceNumber { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }

        public decimal? TotalCost { get; set; }
        public string OrganizationName { get; set; } = null;
        public string ProjectName { get; set; } = null;
        public string Status { get; set; } = "Draft"; // Draft, PendingApproval, Approved, Rejected, Posted, Cancelled, Reversed


        // Child details
        public List<TransactionDetail> Details { get; set; } = new List<TransactionDetail>();
    }

}
