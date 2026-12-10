// ERP.Common/Models/TransactionEnums.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public enum TransactionStatus
    {
        Draft = 0,
        PendingApproval = 1,
        Approved = 2,
        Rejected = 3,
        Posted = 4,
        Cancelled = 5,
        Reversed = 6
    }

    /// <summary>
    /// Business rules for journal (Account.Transactions) status values, which are stored as text.
    /// </summary>
    public static class TransactionStatusRules
    {
        public const string Draft = "Draft";
        public const string PendingApproval = "PendingApproval";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Posted = "Posted";
        public const string Reversed = "Reversed";
        public const string Adjusted = "Adjusted";

        /// <summary>Journals that may still be edited or deleted.</summary>
        public static bool IsEditable(string status)
        {
            return string.IsNullOrEmpty(status) || status == Draft || status == Rejected;
        }

        /// <summary>Journals that may be reversed / corrected.</summary>
        public static bool CanAdjust(string status)
        {
            return status != Reversed && status != Rejected;
        }
    }

    public enum ApprovalStatus
    {
        Pending = 0,
        Approved = 1,
        Rejected = 2,
        Cancelled = 3
    }

    public enum BulkImportStatus
    {
        Pending = 0,
        Processing = 1,
        Completed = 2,
        Failed = 3,
        PartialSuccess = 4
    }

    public enum AdjustmentType
    {
        Correction = 0,
        Reversal = 1,
        Adjustment = 2,
        Reclassification = 3
    }
}