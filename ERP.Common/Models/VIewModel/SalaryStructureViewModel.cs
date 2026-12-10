using System;
using System.Collections.Generic;

namespace ERP.Common.ViewModels
{
    public class SalaryStructureViewModel
    {
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string EmployeeCode { get; set; }
        public string DepartmentName { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public List<SalaryComponentDetailViewModel> Components { get; set; }
        public decimal TotalEarnings { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal NetSalary { get; set; }
    }

    public class SalaryComponentDetailViewModel
    {
        public int ComponentId { get; set; }
        public string ComponentName { get; set; }
        public string ComponentType { get; set; }
        public decimal Amount { get; set; }
        public bool IsTaxable { get; set; }
    }

    public class EmployeeSalaryStructureRequest
    {
        public int EmployeeId { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public List<SalaryComponentAmount> Components { get; set; }
    }

    public class SalaryComponentAmount
    {
        public int ComponentId { get; set; }
        public decimal Amount { get; set; }
    }

    public class LoanViewModel
    {
        public int LoanId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string Type { get; set; }
        public decimal PrincipalAmount { get; set; }
        public decimal MonthlyInstallment { get; set; }
        public decimal RemainingBalance { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string Status { get; set; }
        public int RemainingMonths { get; set; }
    }

    public class SalaryPaymentViewModel
    {
        public int PaymentId { get; set; }
        public int PayrollId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string PaymentMethod { get; set; }
        public DateTime PaymentDate { get; set; }
        public string PaymentReference { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; }
        public long? TransactionId { get; set; }
    }
}