using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    [Table("AccountHeads", Schema = "Account")]
    public class AccountHead
    {
        [Key]
        public int HeadID { get; set; }
        public string HeadName { get; set; }
        public string Description { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public string Status { get; set; } = "1";

        public int AccountTypeID { get; set; }
        public string AccountTypeName { get; set; }
        //public AccountType AccountType { get; set; }

        //public ICollection<Account> Accounts { get; set; }
    }

    public enum AccountHeadStatus
    {
        Active = 1,             // Head is active and usable
        Inactive = 2,           // Temporarily disabled
        Hidden = 3,             // Hidden from UI but still exists
        ReadOnly = 4,           // View-only, cannot edit
        Locked = 5,             // Locked due to dependency or system rule
        Unlocked = 6,           // Previously locked, now editable
        PendingApproval = 7,    // Waiting for admin/manager approval
        Approved = 8,           // Approved and finalized
        Rejected = 9,           // Rejected by admin or system validation
        Draft = 10,             // Created but not yet finalized
        Processing = 11,        // Currently being processed
        Completed = 12,         // Task or workflow completed
        Archived = 13,          // Moved to archive, not editable
        Deleted = 14,           // Soft-deleted (IsDeleted = true)
        Suspended = 15,         // Temporarily paused or blocked
        SystemGenerated = 16,   // Created automatically by the system
        Custom = 17,            // User-defined status
        Reviewed = 18,          // Reviewed but not approved yet
        Restored = 19,          // Previously deleted/restored
        Closed = 20,            // No longer in use or finalized
        OnHold = 21,            // Temporarily held
        Verified = 22           // Checked and verified by admin or auditor
    }

}
