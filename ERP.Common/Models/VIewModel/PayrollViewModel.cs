using System;
using System.Collections.Generic;

namespace ERP.Common.ViewModels
{
    public class PayrollViewModel
    {
        public int PayrollId { get; set; }
        public int PeriodId { get; set; }
        public string PeriodName { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string EmployeeCode { get; set; }
        public string DepartmentName { get; set; }
        public string DesignationName { get; set; }
        public decimal GrossSalary { get; set; }
        public decimal TotalDeduction { get; set; }
        public decimal NetSalary { get; set; }
        public string Status { get; set; }
        public DateTime? GeneratedOn { get; set; }
        public DateTime? ApprovedOn { get; set; }
        public List<PayrollDetailViewModel> Details { get; set; }
    }

    public class PayrollDetailViewModel
    {
        public int Id { get; set; }
        public int ComponentId { get; set; }
        public string ComponentName { get; set; }
        public string ComponentType { get; set; }
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
        public string Reference { get; set; }
    }

    public class GeneratePayrollRequest
    {
        public int PeriodId { get; set; }
        public List<int> EmployeeIds { get; set; } // Null = all active employees
    }

    public class PayrollFilterRequest
    {
        public int? PeriodId { get; set; }
        public int? EmployeeId { get; set; }
        public string Status { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }

    public class PayrollSummaryViewModel
    {
        public int PeriodId { get; set; }
        public string PeriodName { get; set; }
        public int TotalEmployees { get; set; }
        public decimal TotalGrossSalary { get; set; }
        public decimal TotalDeduction { get; set; }
        public decimal TotalNetSalary { get; set; }
        public string Status { get; set; }
        // Counts per payroll status (script 04 workflow). Totals above exclude Rejected payrolls.
        public int DraftCount { get; set; }
        public int PendingReviewCount { get; set; }
        public int PendingApprovalCount { get; set; }
        public int ApprovedCount { get; set; }
        public int PartiallyPaidCount { get; set; }
        public int PaidCount { get; set; }
        public int RejectedCount { get; set; }
        public decimal TotalPaidAmount { get; set; }
        /// <summary>SUM(NetSalary - PaidAmount) of approved / partially paid payrolls.</summary>
        public decimal TotalRemainingAmount { get; set; }
        /// <summary>Retired statuses (before script 04 'Generated' / 'Reviewed'); kept for API compatibility, normally 0.</summary>
        public int GeneratedCount { get; set; }
        public int ReviewedCount { get; set; }
    }
}