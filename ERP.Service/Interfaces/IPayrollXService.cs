using ERP.Common.Models;
using ERP.Common.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface IPayrollXService
    {
        #region Salary Components
        Task<IEnumerable<SalaryComponent>> GetAllSalaryComponentsAsync();
        Task<SalaryComponent> GetSalaryComponentByIdAsync(int id);
        Task<int> CreateSalaryComponentAsync(SalaryComponent entity);
        Task<bool> UpdateSalaryComponentAsync(SalaryComponent entity);
        Task<bool> DeleteSalaryComponentAsync(int id);
        Task<IEnumerable<SalaryComponent>> GetEarningComponentsAsync();
        Task<IEnumerable<SalaryComponent>> GetDeductionComponentsAsync();
        #endregion

        #region Employee Salary Structure
        Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresAsync(int employeeId);
        Task<EmployeeSalaryStructure> GetEmployeeSalaryStructureByIdAsync(int id);
        //Task<bool> AssignSalaryStructureAsync(EmployeeSalaryStructureRequest request);
        Task<bool> UpdateSalaryStructureAsync(EmployeeSalaryStructure entity);
        Task<bool> DeleteSalaryStructureAsync(int id);
        Task<SalaryStructureViewModel> GetEmployeeSalaryStructureViewAsync(int employeeId, DateTime? effectiveDate = null);
        #endregion

        #region Payroll Periods
        Task<IEnumerable<PayrollPeriod>> GetAllPayrollPeriodsAsync();
        Task<PayrollPeriod> GetPayrollPeriodByIdAsync(int id);
        Task<int> CreatePayrollPeriodAsync(PayrollPeriod entity);
        Task<bool> UpdatePayrollPeriodAsync(PayrollPeriod entity);
        Task<bool> DeletePayrollPeriodAsync(int id);
        Task<bool> IsPeriodOverlappingAsync(DateTime startDate, DateTime endDate, int? excludeId = null);
        #endregion

        #region Payroll Generation
        Task<GeneratePayrollResult> GeneratePayrollAsync(int periodId, List<int> employeeIds = null);
        Task<bool> RegeneratePayrollAsync(int periodId);
        Task<bool> LockPayrollPeriodAsync(int periodId);
        #endregion

        #region Payroll Workflow
        Task<bool> ReviewPayrollAsync(int payrollId, Guid reviewerId);
        Task<bool> ApprovePayrollAsync(int payrollId, Guid approverId);
        Task<bool> RejectPayrollAsync(int payrollId, Guid rejectorId, string remarks);
        Task<bool> CanTransitionStatusAsync(int payrollId, string targetStatus);
        #endregion

        #region Payroll Query
        Task<Payroll> GetPayrollByIdAsync(int id);
        Task<IEnumerable<Payroll>> GetPayrollsByPeriodIdAsync(int periodId);
        Task<IEnumerable<Payroll>> GetPayrollsByEmployeeIdAsync(int employeeId);
        Task<IEnumerable<PayrollDetail>> GetPayrollDetailsAsync(int payrollId);
        Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId);
        #endregion

        #region Employee Loans
        Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansAsync(int employeeId);
        Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id);
        Task<int> CreateEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> DeleteEmployeeLoanAsync(int id);
        Task<decimal> GetActiveLoanDeductionAsync(int employeeId);
        #endregion

        #region Salary Payments
        Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByPayrollIdAsync(int payrollId);
        Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id);
        Task<int> CreateSalaryPaymentAsync(SalaryPayment entity);
        //Task<bool> ProcessSalaryPaymentAsync(int payrollId, SalaryPaymentRequest request);
        Task<bool> UpdateSalaryPaymentStatusAsync(int paymentId, string status);
        #endregion

        #region Reports
        Task<byte[]> GeneratePayslipAsync(int payrollId);
        Task<byte[]> GenerateSalarySheetAsync(int periodId);
        Task<byte[]> GenerateDepartmentSummaryAsync(int periodId);
        Task<byte[]> GenerateTaxReportAsync(int periodId);
        Task<byte[]> GenerateBankTransferFileAsync(int periodId);
        #endregion

        #region Audit
        Task<IEnumerable<PayrollAuditTrail>> GetAuditTrailsAsync(int payrollId);
        #endregion

        #region Phase 2 - Overtime & Bonus
        Task<int> AddOvertimeEntryAsync(OvertimeEntry entity);
        Task<bool> UpdateOvertimeEntryAsync(OvertimeEntry entity);
        Task<bool> DeleteOvertimeEntryAsync(int id);
        Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByPeriodAsync(int periodId);
        Task<int> AddBonusEntryAsync(BonusEntry entity);
        Task<bool> UpdateBonusEntryAsync(BonusEntry entity);
        Task<bool> DeleteBonusEntryAsync(int id);
        Task<IEnumerable<BonusEntry>> GetBonusEntriesByPeriodAsync(int periodId);
        #endregion


    }


}