using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    
        public class ExcelExportRequest
        {
            public string ReportType { get; set; }
            public JournalEntryFilterModel JournalFilter { get; set; }
            public ARAgingFilterModel ARAgingFilter { get; set; }
            public string FileName { get; set; }
            public string WorksheetName { get; set; }
        }

        public class ExcelExportResponse
        {
            public byte[] FileContent { get; set; }
            public string FileName { get; set; }
            public string ContentType { get; set; }
        }
    
}
