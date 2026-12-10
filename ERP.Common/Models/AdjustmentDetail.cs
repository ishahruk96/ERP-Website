// ERP.Common/Models/AdjustmentDetail.cs
using System;

namespace ERP.Common.Models
{
    public class AdjustmentDetail
    {
        public int AccountID { get; set; }
        public decimal OriginalDebit { get; set; }
        public decimal OriginalCredit { get; set; }
        public decimal AdjustedDebit { get; set; }
        public decimal AdjustedCredit { get; set; }
        public string Notes { get; set; }
    }
}