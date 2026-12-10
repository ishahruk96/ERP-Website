using ERP.Common.Models;
using ERP.Common.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IPayrollRepository
    {
        #region Salary Components
        Task<IEnumerable<SalaryComponent>> GetAllSalaryComponentsAsync();
        Task<SalaryComponent> GetSalaryComponentByIdAsync(int id);
        Task<int> AddSalaryComponentAsync(SalaryComponent entity);
        Task<bool> UpdateSalaryComponentAsync(SalaryComponent entity);
        Task<bool> DeleteSalaryComponentAsync(int id);
        Task<bool> ComponentNameExistsAsync(string name, int? excludeId = null);
        Task<IEnumerable<SalaryComponent>> GetSalaryComponentsByTypeAsync(string componentType);
        #endregion

        #region Employee Salary Structure
        Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresAsync(int employeeId);
        Task<EmployeeSalaryStructure> GetEmployeeSalaryStructureByIdAsync(int id);
        Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresByEmployeeAndDateAsync(int employeeId, DateTime date);
        Task<int> AddEmployeeSalaryStructureAsync(EmployeeSalaryStructure entity);
        Task<bool> UpdateEmployeeSalaryStructureAsync(EmployeeSalaryStructure entity);
        Task<bool> DeleteEmployeeSalaryStructureAsync(int id);
        Task<bool> DeactivateOldStructuresAsync(int employeeId, DateTime effectiveFrom);
        #endregion

        #region Payroll Periods
        Task<IEnumerable<PayrollPeriod>> GetAllPayrollPeriodsAsync();
        Task<PayrollPeriod> GetPayrollPeriodByIdAsync(int id);
        Task<PayrollPeriod> GetPayrollPeriodByDateAsync(DateTime date);
        Task<int> AddPayrollPeriodAsync(PayrollPeriod entity);
        Task<bool> UpdatePayrollPeriodAsync(PayrollPeriod entity);
        Task<bool> DeletePayrollPeriodAsync(int id);
        Task<bool> IsPeriodOverlappingAsync(DateTime startDate, DateTime endDate, int? excludeId = null);
        #endregion

        #region Payrolls
        Task<IEnumerable<Payroll>> GetPayrollsByPeriodIdAsync(int periodId);
        Task<Payroll> GetPayrollByEmployeeAndPeriodAsync(int employeeId, int periodId);
        Task<Payroll> GetPayrollByIdAsync(int id);
        Task<int> AddPayrollAsync(Payroll entity);
        Task<bool> UpdatePayrollAsync(Payroll entity);
        Task<bool> DeletePayrollAsync(int id);
        Task<IEnumerable<Payroll>> GetPayrollsByStatusAsync(string status);
        Task<IEnumerable<Payroll>> GetPayrollsByDateRangeAsync(DateTime fromDate, DateTime toDate);
        Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId);
        #endregion

        #region Payroll Details
        Task<IEnumerable<PayrollDetail>> GetPayrollDetailsByPayrollIdAsync(int payrollId);
        Task<int> AddPayrollDetailAsync(PayrollDetail entity);
        Task<bool> AddPayrollDetailsBulkAsync(IEnumerable<PayrollDetail> details);
        Task<bool> DeletePayrollDetailsByPayrollIdAsync(int payrollId);
        Task<decimal> GetTotalEarningsByPayrollIdAsync(int payrollId);
        Task<decimal> GetTotalDeductionsByPayrollIdAsync(int payrollId);
        #endregion

        #region Employee Loans
        Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansByEmployeeIdAsync(int employeeId);
        Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id);
        Task<IEnumerable<EmployeeLoan>> GetActiveEmployeeLoansAsync(int employeeId);
        Task<int> AddEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity);
        Task<bool> DeleteEmployeeLoanAsync(int id);
        Task<bool> UpdateLoanRemainingBalanceAsync(int loanId, decimal amount);
        #endregion

        #region Salary Payments
        Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByPayrollIdAsync(int payrollId);
        Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id);
        Task<int> AddSalaryPaymentAsync(SalaryPayment entity);
        Task<bool> UpdateSalaryPaymentAsync(SalaryPayment entity);
        Task<bool> DeleteSalaryPaymentAsync(int id);
        Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByStatusAsync(string status);
        #endregion

        #region Audit Trail
        Task<int> AddAuditTrailAsync(PayrollAuditTrail audit);
        Task<IEnumerable<PayrollAuditTrail>> GetAuditTrailsByPayrollIdAsync(int payrollId);
        #endregion

        #region Overtime (Phase 2)
        Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByPeriodAsync(int periodId);
        Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByEmployeeAsync(int employeeId);
        Task<int> AddOvertimeEntryAsync(OvertimeEntry entity);
        Task<bool> UpdateOvertimeEntryAsync(OvertimeEntry entity);
        Task<bool> DeleteOvertimeEntryAsync(int id);
        #endregion

        #region Bonus (Phase 2)
        Task<IEnumerable<BonusEntry>> GetBonusEntriesByPeriodAsync(int periodId);
        Task<IEnumerable<BonusEntry>> GetBonusEntriesByEmployeeAsync(int employeeId);
        Task<int> AddBonusEntryAsync(BonusEntry entity);
        Task<bool> UpdateBonusEntryAsync(BonusEntry entity);
        Task<bool> DeleteBonusEntryAsync(int id);
        #endregion

        #region Reports
        Task<IEnumerable<Payroll>> GetPayrollsForReportAsync(int periodId, int? departmentId = null);
        Task<Dictionary<string, decimal>> GetDepartmentWiseSalarySummaryAsync(int periodId);
        Task<IEnumerable<PayrollDetail>> GetTaxReportDataAsync(int periodId);
        #endregion


        // Add these methods to IPayrollRepository.cs

        // For bulk salary structure assignment
        Task<bool> AddEmployeeSalaryStructuresBulkAsync(List<EmployeeSalaryStructure> structures);

        // For payment transaction
        Task<bool> ProcessSalaryPaymentTransactionAsync(SalaryPayment payment, Payroll payroll, PayrollAuditTrail audit);

        // Accounting integration (atomic: document + journal in one SQL transaction)
        Task<long> ApprovePayrollWithJournalAsync(int payrollId, Guid approverId, JournalPostingRequest journal,
            IEnumerable<KeyValuePair<int, decimal>> loanRecoveries, PayrollAuditTrail audit);

        // Salary payment cycle (PayrollRepository.Cycle.cs)
        Task<bool> TransitionPayrollStatusAsync(int payrollId, string[] fromStatuses, string toStatus, Guid userId, string remarks);
        Task<List<int>> AddSalaryPaymentsWithJournalAsync(IList<SalaryPaymentPosting> postings);
        Task<SalaryPayment> CancelSalaryPaymentAsync(int paymentId, string reason, Guid userId, DateTime reversalDate);
        Task<IEnumerable<SalaryPaymentRow>> GetSalaryPaymentRowsAsync(int? payrollId, int? employeeId, int? periodId, DateTime? fromDate, DateTime? toDate, string status = null);
        Task<IEnumerable<PayrollPaymentStatusRow>> GetPaymentStatusRowsAsync(PayrollStatusFilter filter);
        Task<IEnumerable<PayrollReportRow>> GetPayrollSummaryReportAsync(string groupBy, int? periodId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<PayrollReportRow>> GetDeductionReportAsync(int? periodId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<PayrollReportRow>> GetMonthlyPaymentSummaryAsync(DateTime? fromDate, DateTime? toDate, int? employeeId);
        Task<IEnumerable<SalaryLedgerRow>> GetAccountLedgerAsync(int accountId, DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<SalaryLedgerRow>> GetSalaryJournalsAsync(DateTime? fromDate, DateTime? toDate);
        Task<IEnumerable<PayrollException>> GetPayrollExceptionsAsync(int periodId);
        Task<IEnumerable<Employee>> GetEligibleEmployeesForPeriodAsync(DateTime start, DateTime end);
        Task<decimal> GetAbsentDaysAsync(int employeeId, DateTime start, DateTime end);
        Task<IEnumerable<EmployeeSalaryStructure>> GetSalaryStructureHistoryAsync(int employeeId);
        Task<IEnumerable<EmployeeLoan>> GetLoansAsync(int? employeeId, string status);
        Task<EmployeeLoan> GetLoanAsync(int loanId);
        Task<IEnumerable<LoanTransaction>> GetLoanTransactionsAsync(int loanId);
        Task<bool> ApproveLoanAsync(int loanId, Guid approverId, JournalPostingRequest disbursementJournal, int? paymentAccountId, DateTime disbursedOn);
        Task<bool> RejectLoanAsync(int loanId, Guid userId, string reason);
        Task<bool> HasPostedInstallmentAsync(int loanId);

        // Approved unpaid leave days inside a period (from HR leave requests)
        Task<decimal> GetUnpaidLeaveDaysAsync(int employeeId, DateTime startDate, DateTime endDate);
    }
}