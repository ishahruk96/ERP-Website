using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class ARAgingModel
    {
        public Guid CustomerID { get; set; }
        public string CustomerName { get; set; }
        public string CustomerCode { get; set; }
        public int OrganizationID { get; set; }
        public string OrganizationName { get; set; }
        public int ProjectID { get; set; }
        public string ProjectName { get; set; }
        public decimal CurrentAmount { get; set; }
        public decimal Days31_60 { get; set; }
        public decimal Days61_90 { get; set; }
        public decimal DaysOver90 { get; set; }
        public decimal TotalAmount { get; set; }
        public int TransactionCount { get; set; }
    }


    public class ARAgingResponse
    {
        public List<ARAgingModel> ARAgingData { get; set; }
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

        // Summary totals
        public decimal TotalCurrent { get; set; }
        public decimal Total31_60 { get; set; }
        public decimal Total61_90 { get; set; }
        public decimal TotalOver90 { get; set; }
        public decimal GrandTotal { get; set; }
    }

    public class FilterOptionModel
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    public class FilterOptions
    {
        public List<FilterOptionModel> Organizations { get; set; }
        public List<FilterOptionModel> Projects { get; set; }
        public List<FilterOptionModel> Accounts { get; set; }
        public List<FilterOptionModel> Customers { get; set; }
    }
}
