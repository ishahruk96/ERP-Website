// ERP.Common/Models/AdjustmentDto.cs
using System;
using System.Collections.Generic;

namespace ERP.Common.Models
{
    public class AdjustmentDto
    {
        public long AdjustmentID { get; set; }
        public long OriginalTransactionID { get; set; }
        public long? AdjustmentTransactionID { get; set; }
        public string AdjustmentType { get; set; } // Reversal, Correction, Adjustment
        public string Reason { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; } // Draft, Submitted, Approved, Posted, Rejected
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }

        // Additional properties for display
        public string OriginalReference { get; set; }
        public string OriginalDescription { get; set; }
        public List<AdjustmentDetail> Details { get; set; }
    }
}