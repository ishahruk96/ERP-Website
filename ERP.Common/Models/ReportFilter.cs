using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class ReportFilter
    {
        public int? ProjectId { get; set; }
        public int? CompanyId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class JournalEntryFilterModel
    {
        public int? OrganizationID { get; set; }
        public int? ProjectID { get; set; }
        public int? AccountID { get; set; }
        public int? HeadID { get; set; }
        public int? TypeID { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class ARAgingFilterModel
    {
        public int? OrganizationID { get; set; }
        public int? ProjectID { get; set; }
        public int? AccountID { get; set; }
        public Guid? CustomerID { get; set; }
        public DateTime? AsOfDate { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

}
