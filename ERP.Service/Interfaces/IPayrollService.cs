using ERP.Common.Models;
using ERP.Common.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ERP.Data.Repositories;

namespace ERP.Service.Interfaces
{
    public interface IPayrollService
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
        Task<bool> AssignSalaryStructureAsync(EmployeeSalaryStructureRequest request);
        Task<bool> UpdateSalaryStructureAsync(EmployeeSalaryStructure entity);
        Task<bool> DeleteSalaryStructureAsync(int id);
        Task<SalaryStructureViewModel> GetEmployeeSalaryStructureViewAsync(int employeeId, DateTime? effectiveDate = null);
        Task<IEnumerable<EmployeeSalaryStructure>> GetSalaryStructureHistoryAsync(int employeeId);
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
        Task<GeneratePayrollResult> GeneratePayrollAsync(int periodId, List<int> employeeIds = null, Guid? preparedBy = null);
        Task<bool> RegeneratePayrollAsync(int periodId);
        Task<bool> RegeneratePayrollAsync(int periodId, Guid? preparedBy);
        Task<bool> LockPayrollPeriodAsync(int periodId);
        #endregion

        #region Payroll Workflow
        Task<bool> SubmitPayrollAsync(int payrollId, Guid userId);
        Task<bool> ReviewPayrollAsync(int payrollId, Guid reviewerId);
        Task<bool> ApprovePayrollAsync(int payrollId, Guid approverId);
        Task<bool> RejectPayrollAsync(int payrollId, Guid rejectorId, string remarks);
        Task<bool> CanTransitionStatusAsync(int payrollId, string targetStatus);
        Task<BulkActionResult> BulkWorkflowAsync(int periodId, string action, Guid userId, string remarks);
        Task<IEnumerable<PayrollException>> GetPayrollExceptionsAsync(int periodId);
        #endregion

        #region Payroll Query
        Task<Payroll> GetPayrollByIdAsync(int id);
        Task<IEnumerable<Payroll>> GetPayrollsByPeriodIdAsync(int periodId);
        Task<IEnumerable<Payroll>> GetPayrollsByEmployeeIdAsync(int employeeId);
        Task<IEnumerable<PayrollDetail>> GetPayrollDetailsAsync(int payrollId);
        Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId);
        Task<IEnumerable<PayrollPaymentStatusRow>> GetPaymentStatusAsync(PayrollStatusFilter filter);
        #endregion

        #region Employee Loans
        Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansAsync(int employeeId);
        Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id);
        Task<int> CreateEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> DeleteEmployeeLoanAsync(int id);
        Task<decimal> GetActiveLoanDeductionAsync(int employeeId);
        Task<IEnumerable<EmployeeLoan>> GetLoansAsync(int? employeeId, string status);
        Task<IEnumerable<LoanTransaction>> GetLoanTransactionsAsync(int loanId);
        Task<List<LoanScheduleRow>> GetLoanScheduleAsync(int loanId);
        Task<bool> ApproveLoanAsync(int loanId, Guid approverId, bool disburse, int? paymentAccountId, DateTime? disbursementDate);
        Task<bool> RejectLoanAsync(int loanId, Guid userId, string reason);
        #endregion

        #region Salary Payments
        Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByPayrollIdAsync(int payrollId);
        Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id);
        Task<int> CreateSalaryPaymentAsync(SalaryPayment entity);
        Task<bool> ProcessSalaryPaymentAsync(int payrollId, SalaryPaymentRequest request);
        Task<bool> UpdateSalaryPaymentStatusAsync(int paymentId, string status);
        Task<IEnumerable<SalaryPaymentRow>> GetSalaryPaymentRowsAsync(int? payrollId, int? employeeId, int? periodId, DateTime? fromDate, DateTime? toDate, string status = null);
        Task<BulkActionResult> BulkPaySalariesAsync(BulkSalaryPaymentRequest request, Guid userId);
        Task<bool> CancelSalaryPaymentAsync(int paymentId, string reason, Guid userId);
        #endregion

        #region Reports
        Task<byte[]> GeneratePayslipAsync(int payrollId);
        Task<byte[]> GenerateSalarySheetAsync(int periodId);
        Task<byte[]> GenerateDepartmentSummaryAsync(int periodId);
        Task<byte[]> GenerateTaxReportAsync(int periodId);
        Task<byte[]> GenerateBankTransferFileAsync(int periodId);
        Task<IEnumerable<PayrollReportRow>> GetPayrollSummaryReportAsync(string groupBy, int? periodId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<PayrollReportRow>> GetDeductionReportAsync(int? periodId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<PayrollReportRow>> GetMonthlyPaymentSummaryAsync(DateTime? fromDate, DateTime? toDate, int? employeeId);
        Task<(AccountMapping Mapping, IEnumerable<SalaryLedgerRow> Rows)> GetSalaryLedgerAsync(string mappingKey, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<SalaryLedgerRow>> GetSalaryJournalsAsync(DateTime? fromDate, DateTime? toDate);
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

    public class GeneratePayrollResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public int GeneratedCount { get; set; }
        public int FailedCount { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public int PeriodId { get; set; }
    }

    public class SalaryPaymentRequest
    {
        public int PayrollId { get; set; }
        public string PaymentMethod { get; set; }
        public DateTime PaymentDate { get; set; }
        public string PaymentReference { get; set; }
        /// <summary>0 = pay the full remaining amount; otherwise a partial payment.</summary>
        public decimal Amount { get; set; }
        /// <summary>Cash / bank account paid from; empty = the posting setup's payment account.</summary>
        public int? PaymentAccountID { get; set; }
        public Guid CreatedBy { get; set; }
    }

    public class BulkActionResult
    {
        public int Succeeded { get; set; }
        public int Failed { get; set; }
        public string Reference { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
    }


}