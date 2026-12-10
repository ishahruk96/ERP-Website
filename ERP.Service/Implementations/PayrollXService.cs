using ERP.Common.Models;
using ERP.Common.ViewModels;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace ERP.Service.Implementations
{
    /// <summary>
    /// LEGACY copy of the payroll service (PayrollX). Not used by any page, API or job: PayrollXController only
    /// redirects to the real payroll module. Its workflow methods still use the retired statuses 'Generated' /
    /// 'Reviewed', which payroll.Payrolls no longer accepts (CK_Payrolls_Status, script 04), and it has no
    /// segregation of duties and no journal posting. Every method that creates payrolls or changes a payroll /
    /// payment status therefore refuses to run; use PayrollService instead.
    /// </summary>
    public class PayrollXService : IPayrollXService
    {
        private static readonly bool LegacyWorkflowDisabled = true;

        private static NotSupportedException LegacyWorkflowError()
        {
            return new NotSupportedException("The legacy PayrollX workflow is disabled. Use the Payroll module (PayrollService).");
        }

        private readonly IPayrollRepository _payrollRepository;
        private readonly IAccountRepository _accountRepository;
        private readonly IHRRepository _hrRepository;
        //  private readonly ITransactionsService _transactionsService;
       // private readonly ILog _logger;

        public PayrollXService(
            IPayrollRepository payrollRepository,
             IAccountRepository accountRepository,
           IHRRepository hrRepository
            // ITransactionsService transactionsService,
           // ILog logger
           )
        {
            _payrollRepository = payrollRepository;
            _accountRepository = accountRepository;
            _hrRepository = hrRepository;
          //  _logger = logger;
            
        }

        #region Salary Components

        public async Task<IEnumerable<SalaryComponent>> GetAllSalaryComponentsAsync()
        {
            return await _payrollRepository.GetAllSalaryComponentsAsync();
        }

        public async Task<SalaryComponent> GetSalaryComponentByIdAsync(int id)
        {
            return await _payrollRepository.GetSalaryComponentByIdAsync(id);
        }

        public async Task<int> CreateSalaryComponentAsync(SalaryComponent entity)
        {
            if (await _payrollRepository.ComponentNameExistsAsync(entity.Name))
                throw new InvalidOperationException($"Component '{entity.Name}' already exists.");

            return await _payrollRepository.AddSalaryComponentAsync(entity);
        }

        public async Task<bool> UpdateSalaryComponentAsync(SalaryComponent entity)
        {
            if (await _payrollRepository.ComponentNameExistsAsync(entity.Name, entity.ComponentId))
                throw new InvalidOperationException($"Component '{entity.Name}' already exists.");

            return await _payrollRepository.UpdateSalaryComponentAsync(entity);
        }

        public async Task<bool> DeleteSalaryComponentAsync(int id)
        {
            return await _payrollRepository.DeleteSalaryComponentAsync(id);
        }

        public async Task<IEnumerable<SalaryComponent>> GetEarningComponentsAsync()
        {
            return await _payrollRepository.GetSalaryComponentsByTypeAsync("Earning");
        }

        public async Task<IEnumerable<SalaryComponent>> GetDeductionComponentsAsync()
        {
            return await _payrollRepository.GetSalaryComponentsByTypeAsync("Deduction");
        }

        #endregion


        #region Employee Salary Structure

        public async Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresAsync(int employeeId)
        {
            return await _payrollRepository.GetEmployeeSalaryStructuresAsync(employeeId);
        }

        public async Task<EmployeeSalaryStructure> GetEmployeeSalaryStructureByIdAsync(int id)
        {
            return await _payrollRepository.GetEmployeeSalaryStructureByIdAsync(id);
        }



        public async Task<bool> AssignSalaryStructureAsync(EmployeeSalaryStructureRequest request)
        {
            try
            {
                // Deactivate old structures
                await _payrollRepository.DeactivateOldStructuresAsync(request.EmployeeId, request.EffectiveFrom);

                // Add new structures using repository transaction
                var structures = new List<EmployeeSalaryStructure>();
                foreach (var component in request.Components)
                {
                    var structure = new EmployeeSalaryStructure
                    {
                        EmployeeId = request.EmployeeId,
                        ComponentId = component.ComponentId,
                        Amount = component.Amount,
                        EffectiveFrom = request.EffectiveFrom,
                        EffectiveTo = null,
                        IsActive = true
                    };
                    structures.Add(structure);
                }

                var result = await _payrollRepository.AddEmployeeSalaryStructuresBulkAsync(structures);

               // _logger.Info($"Salary structure assigned for EmployeeId: {request.EmployeeId}");
                return result;
            }
            catch (Exception ex)
            {
              //  _logger.Error($"Error assigning salary structure for EmployeeId: {request.EmployeeId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateSalaryStructureAsync(EmployeeSalaryStructure entity)
        {
            return await _payrollRepository.UpdateEmployeeSalaryStructureAsync(entity);
        }

        public async Task<bool> DeleteSalaryStructureAsync(int id)
        {
            return await _payrollRepository.DeleteEmployeeSalaryStructureAsync(id);
        }

        public async Task<SalaryStructureViewModel> GetEmployeeSalaryStructureViewAsync(int employeeId, DateTime? effectiveDate = null)
        {
            var date = effectiveDate ?? DateTime.Now;
            var structures = await _payrollRepository.GetEmployeeSalaryStructuresByEmployeeAndDateAsync(employeeId, date);
            var employee = await _hrRepository.GetEmployeeByIdAsync(employeeId);

            if (employee == null)
                throw new ArgumentException($"Employee not found: {employeeId}");

            var viewModel = new SalaryStructureViewModel
            {
                EmployeeId = employeeId,
                EmployeeName = $"{employee.FirstName} {employee.LastName}",
                EmployeeCode = employee.EmployeeCode,
                DepartmentName = employee.DepartmentName,
                EffectiveFrom = date,
                Components = new List<SalaryComponentDetailViewModel>(),
                TotalEarnings = 0,
                TotalDeductions = 0
            };

            foreach (var structure in structures)
            {
                var component = new SalaryComponentDetailViewModel
                {
                    ComponentId = structure.ComponentId,
                    ComponentName = structure.ComponentName,
                    ComponentType = structure.ComponentType,
                    Amount = structure.Amount,
                    IsTaxable = structure.IsTaxable
                };
                viewModel.Components.Add(component);

                if (structure.ComponentType == "Earning")
                    viewModel.TotalEarnings += structure.Amount;
                else
                    viewModel.TotalDeductions += structure.Amount;
            }

            viewModel.NetSalary = viewModel.TotalEarnings - viewModel.TotalDeductions;
            return viewModel;
        }

        #endregion

        #region Payroll Periods

        public async Task<IEnumerable<PayrollPeriod>> GetAllPayrollPeriodsAsync()
        {
            return await _payrollRepository.GetAllPayrollPeriodsAsync();
        }

        public async Task<PayrollPeriod> GetPayrollPeriodByIdAsync(int id)
        {
            return await _payrollRepository.GetPayrollPeriodByIdAsync(id);
        }

        public async Task<int> CreatePayrollPeriodAsync(PayrollPeriod entity)
        {
            if (await _payrollRepository.IsPeriodOverlappingAsync(entity.StartDate, entity.EndDate))
                throw new InvalidOperationException("Payroll period overlaps with an existing period.");

            entity.Status = "Draft";
            return await _payrollRepository.AddPayrollPeriodAsync(entity);
        }

        public async Task<bool> UpdatePayrollPeriodAsync(PayrollPeriod entity)
        {
            var existing = await _payrollRepository.GetPayrollPeriodByIdAsync(entity.PeriodId);
            if (existing == null)
                throw new ArgumentException($"Payroll period not found: {entity.PeriodId}");

            if (existing.Status != "Draft" && entity.Status != existing.Status)
                throw new InvalidOperationException($"Cannot modify period in '{existing.Status}' status.");

            if (await _payrollRepository.IsPeriodOverlappingAsync(entity.StartDate, entity.EndDate, entity.PeriodId))
                throw new InvalidOperationException("Payroll period overlaps with an existing period.");

            return await _payrollRepository.UpdatePayrollPeriodAsync(entity);
        }

        public async Task<bool> DeletePayrollPeriodAsync(int id)
        {
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(id);
            if (period == null)
                return false;

            if (period.Status != "Draft")
                throw new InvalidOperationException($"Cannot delete period in '{period.Status}' status.");

            return await _payrollRepository.DeletePayrollPeriodAsync(id);
        }

        public async Task<bool> IsPeriodOverlappingAsync(DateTime startDate, DateTime endDate, int? excludeId = null)
        {
            return await _payrollRepository.IsPeriodOverlappingAsync(startDate, endDate, excludeId);
        }

        #endregion

        #region Payroll Generation

        public async Task<GeneratePayrollResult> GeneratePayrollAsync(int periodId, List<int> employeeIds = null)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var result = new GeneratePayrollResult { PeriodId = periodId };

            try
            {
                var period = await _payrollRepository.GetPayrollPeriodByIdAsync(periodId);
                if (period == null)
                {
                    result.Success = false;
                    result.Message = "Payroll period not found.";
                    return result;
                }

                if (period.Status != "Draft")
                {
                    result.Success = false;
                    result.Message = $"Cannot generate payroll for period in '{period.Status}' status.";
                    return result;
                }

                // Get employees
                IEnumerable<Employee> employees;
                if (employeeIds != null && employeeIds.Any())
                {
                    employees = await _hrRepository.GetEmployeesByIdsAsync(employeeIds);
                }
                else
                {
                    employees = await _hrRepository.GetActiveEmployeesAsync();
                }

                if (!employees.Any())
                {
                    result.Success = false;
                    result.Message = "No active employees found.";
                    return result;
                }

                // Check if payroll already exists for this period
                var existingPayrolls = await _payrollRepository.GetPayrollsByPeriodIdAsync(periodId);
                if (existingPayrolls.Any())
                {
                    // Delete existing payrolls to regenerate
                    foreach (var payroll in existingPayrolls)
                    {
                        await _payrollRepository.DeletePayrollAsync(payroll.PayrollId);
                    }
                }

                int generatedCount = 0;
                int failedCount = 0;

                foreach (var employee in employees)
                {
                    try
                    {
                        await GeneratePayrollForEmployeeAsync(periodId, employee.EmployeeID, period);
                        generatedCount++;
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        result.Errors.Add($"Employee {employee.EmployeeID} - {employee.FirstName} {employee.LastName}: {ex.Message}");
                     //   _logger.Error($"Error generating payroll for EmployeeId: {employee.EmployeeID}", ex);
                    }
                }

                // Update period status
                period.Status = "Generated";
                await _payrollRepository.UpdatePayrollPeriodAsync(period);

                result.Success = true;
                result.Message = $"Payroll generated successfully. {generatedCount} employees processed, {failedCount} failed.";
                result.GeneratedCount = generatedCount;
                result.FailedCount = failedCount;

             //   _logger.Info($"Payroll generated for period {periodId}. Generated: {generatedCount}, Failed: {failedCount}");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = $"Error generating payroll: {ex.Message}";
              //  _logger.Error($"Error generating payroll for period {periodId}", ex);
            }

            return result;
        }

        private async Task GeneratePayrollForEmployeeAsync(int periodId, int employeeId, PayrollPeriod period)
        {
            // Get employee salary structure for the period
            var structures = await _payrollRepository.GetEmployeeSalaryStructuresByEmployeeAndDateAsync(
                employeeId, period.StartDate);

            if (!structures.Any())
            {
                throw new InvalidOperationException($"No salary structure found for employee {employeeId} for period {period.Name}");
            }

            // Get active loans
            var loans = await _payrollRepository.GetActiveEmployeeLoansAsync(employeeId);

            // Create payroll
            var payroll = new Payroll
            {
                PeriodId = periodId,
                EmployeeId = employeeId,
                Status = "Generated",
                GeneratedOn = DateTime.Now,
                PayrollDetails = new List<PayrollDetail>()
            };

            decimal grossSalary = 0;
            decimal totalDeductions = 0;

            // Add salary components
            foreach (var structure in structures)
            {
                var detail = new PayrollDetail
                {
                    ComponentId = structure.ComponentId,
                    ComponentType = structure.ComponentType,
                    Amount = structure.Amount,
                    IsManual = false
                };
                payroll.PayrollDetails.Add(detail);

                if (structure.ComponentType == "Earning")
                    grossSalary += structure.Amount;
                else
                    totalDeductions += structure.Amount;
            }

            // Add loan deductions
            foreach (var loan in loans)
            {
                if (loan.RemainingBalance > 0)
                {
                    var installment = Math.Min(loan.MonthlyInstallment, loan.RemainingBalance);

                    // Find or create loan deduction component
                    var loanComponent = await GetOrCreateLoanComponentAsync();

                    var detail = new PayrollDetail
                    {
                        ComponentId = loanComponent.ComponentId,
                        ComponentType = "Deduction",
                        Amount = installment,
                        IsManual = false,
                        Reference = $"Loan-{loan.LoanId}"
                    };
                    payroll.PayrollDetails.Add(detail);
                    totalDeductions += installment;

                    // Update loan balance
                    await _payrollRepository.UpdateLoanRemainingBalanceAsync(loan.LoanId, installment);
                }
            }

            // Calculate final values
            payroll.GrossSalary = grossSalary;
            payroll.TotalDeduction = totalDeductions;
            payroll.NetSalary = grossSalary - totalDeductions;

            // Save payroll and details
            var payrollId = await _payrollRepository.AddPayrollAsync(payroll);

            foreach (var detail in payroll.PayrollDetails)
            {
                detail.PayrollId = payrollId;
                await _payrollRepository.AddPayrollDetailAsync(detail);
            }
        }

        private async Task<SalaryComponent> GetOrCreateLoanComponentAsync()
        {
            var components = await _payrollRepository.GetSalaryComponentsByTypeAsync("Deduction");
            var loanComponent = components.FirstOrDefault(c => c.Name.Contains("Loan"));

            if (loanComponent == null)
            {
                // Create loan component if it doesn't exist
                var accountHead = await _accountRepository.GetAccountHeadByNameAndTypeAsync("Employee Loan", 3); // Asset type

                loanComponent = new SalaryComponent
                {
                    Name = "Loan Installment",
                    ComponentType = "Deduction",
                    IsFixed = true,
                    IsTaxable = false,
                    AccountHeadId = accountHead?.HeadID,
                    IsActive = true
                };
                var id = await _payrollRepository.AddSalaryComponentAsync(loanComponent);
                loanComponent.ComponentId = id;
            }

            return loanComponent;
        }

        public async Task<bool> RegeneratePayrollAsync(int periodId)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
                throw new ArgumentException($"Payroll period not found: {periodId}");

            if (period.Status != "Draft" && period.Status != "Generated")
                throw new InvalidOperationException($"Cannot regenerate payroll in '{period.Status}' status.");

            // Delete existing payrolls and regenerate
            var existingPayrolls = await _payrollRepository.GetPayrollsByPeriodIdAsync(periodId);
            foreach (var payroll in existingPayrolls)
            {
                await _payrollRepository.DeletePayrollAsync(payroll.PayrollId);
            }

            var result = await GeneratePayrollAsync(periodId);
            return result.Success;
        }

        public async Task<bool> LockPayrollPeriodAsync(int periodId)
        {
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
                throw new ArgumentException($"Payroll period not found: {periodId}");

            if (period.Status == "Paid")
                throw new InvalidOperationException("Cannot lock a paid period.");

            period.IsLocked = true;
            return await _payrollRepository.UpdatePayrollPeriodAsync(period);
        }

        #endregion

        #region Payroll Workflow

        public async Task<bool> ReviewPayrollAsync(int payrollId, Guid reviewerId)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                throw new ArgumentException($"Payroll not found: {payrollId}");

            if (payroll.Status != "Generated")
                throw new InvalidOperationException($"Cannot review payroll in '{payroll.Status}' status.");

            payroll.Status = "Reviewed";
            payroll.ReviewedBy = reviewerId;
            payroll.ReviewedOn = DateTime.Now;

            var result = await _payrollRepository.UpdatePayrollAsync(payroll);

            if (result)
            {
                // Add audit trail
                await _payrollRepository.AddAuditTrailAsync(new PayrollAuditTrail
                {
                    PayrollId = payrollId,
                    Action = "Reviewed",
                    FromStatus = "Generated",
                    ToStatus = "Reviewed",
                    PerformedBy = reviewerId,
                    Remarks = "Payroll reviewed"
                });
            }

            return result;
        }

        public async Task<bool> ApprovePayrollAsync(int payrollId, Guid approverId)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                throw new ArgumentException($"Payroll not found: {payrollId}");

            if (payroll.Status != "Reviewed")
                throw new InvalidOperationException($"Cannot approve payroll in '{payroll.Status}' status.");

            payroll.Status = "Approved";
            payroll.ApprovedBy = approverId;
            payroll.ApprovedOn = DateTime.Now;

            var result = await _payrollRepository.UpdatePayrollAsync(payroll);

            if (result)
            {
                // Add audit trail
                await _payrollRepository.AddAuditTrailAsync(new PayrollAuditTrail
                {
                    PayrollId = payrollId,
                    Action = "Approved",
                    FromStatus = "Reviewed",
                    ToStatus = "Approved",
                    PerformedBy = approverId,
                    Remarks = "Payroll approved"
                });

                // Post accounting entries on approval
                await PostPayrollAccountingAsync(payrollId);
            }

            return result;
        }

        public async Task<bool> RejectPayrollAsync(int payrollId, Guid rejectorId, string remarks)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                throw new ArgumentException($"Payroll not found: {payrollId}");

            if (payroll.Status != "Generated" && payroll.Status != "Reviewed")
                throw new InvalidOperationException($"Cannot reject payroll in '{payroll.Status}' status.");

            var fromStatus = payroll.Status;
            payroll.Status = "Draft";

            var result = await _payrollRepository.UpdatePayrollAsync(payroll);

            if (result)
            {
                // Add audit trail
                await _payrollRepository.AddAuditTrailAsync(new PayrollAuditTrail
                {
                    PayrollId = payrollId,
                    Action = "Rejected",
                    FromStatus = fromStatus,
                    ToStatus = "Draft",
                    PerformedBy = rejectorId,
                    Remarks = remarks
                });
            }

            return result;
        }

        public async Task<bool> CanTransitionStatusAsync(int payrollId, string targetStatus)
        {
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                return false;

            var validTransitions = new Dictionary<string, List<string>>
            {
                { "Draft", new List<string> { "Generated" } },
                { "Generated", new List<string> { "Reviewed", "Draft" } },
                { "Reviewed", new List<string> { "Approved", "Draft" } },
                { "Approved", new List<string> { "Paid", "Draft" } }
            };

            return validTransitions.ContainsKey(payroll.Status) &&
                   validTransitions[payroll.Status].Contains(targetStatus);
        }

        #endregion

        #region Accounting Integration

        private async Task<bool> PostPayrollAccountingAsync(int payrollId)
        {
            try
            {
                var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
                if (payroll == null)
                    throw new ArgumentException($"Payroll not found: {payrollId}");

                var details = await _payrollRepository.GetPayrollDetailsByPayrollIdAsync(payrollId);
                var period = await _payrollRepository.GetPayrollPeriodByIdAsync(payroll.PeriodId);

                // Get account heads for each component
                var entries = new List<AccountingEntry>();

                // Debit: Salary Expense (Gross Salary)
                var salaryExpenseHead = await _accountRepository.GetAccountHeadByNameAndTypeAsync("Salary Expense", 2); // Expense type
                if (salaryExpenseHead != null)
                {
                    entries.Add(new AccountingEntry
                    {
                        HeadId = salaryExpenseHead.HeadID,
                        Debit = payroll.GrossSalary,
                        Credit = 0,
                        Description = $"Gross Salary - {period.Name}"
                    });
                }

                // Credit: Salary Payable (Net Salary)
                var salaryPayableHead = await _accountRepository.GetAccountHeadByNameAndTypeAsync("Salary Payable", 4); // Liability type
                if (salaryPayableHead != null)
                {
                    entries.Add(new AccountingEntry
                    {
                        HeadId = salaryPayableHead.HeadID,
                        Debit = 0,
                        Credit = payroll.NetSalary,
                        Description = $"Net Salary Payable - {period.Name}"
                    });
                }

                // Group deductions by account head
                var deductionGroups = details
                    .Where(d => d.ComponentType == "Deduction")
                    .GroupBy(d => d.SalaryComponent?.AccountHeadId)
                    .Select(g => new
                    {
                        AccountHeadId = g.Key,
                        Total = g.Sum(d => d.Amount)
                    });

                foreach (var group in deductionGroups)
                {
                    if (group.AccountHeadId.HasValue)
                    {
                        var head = await _accountRepository.GetAccountHeadByIdAsync(group.AccountHeadId.Value);
                        if (head != null)
                        {
                            entries.Add(new AccountingEntry
                            {
                                HeadId = head.HeadID,
                                Debit = 0,
                                Credit = group.Total,
                                Description = $"{head.HeadName} - {period.Name}"
                            });
                        }
                    }
                }

                // Create transaction
                var transaction = new Transaction
                {
                    OrganizationID = 1, // Default organization
                    ProjectID = 1, // Default project
                    TransactionDate = DateTime.Now,
                    Description = $"Payroll Entry - {period.Name}",
                    ReferenceNumber = $"PAY-{period.PeriodId}-{payroll.EmployeeId}",
                    Status = "Approved",
                    IsActive = true,
                    IsDeleted = false
                };

                // Use transactions service to create accounting entry
                // This would need to be implemented based on your accounting module
              //  _logger.Info($"Accounting entries posted for payroll {payrollId}");

                return true;
            }
            catch (Exception ex)
            {
             //   _logger.Error($"Error posting accounting entries for payroll {payrollId}", ex);
                return false;
            }
        }

        #endregion

        #region Payroll Query

        public async Task<Payroll> GetPayrollByIdAsync(int id)
        {
            return await _payrollRepository.GetPayrollByIdAsync(id);
        }

        public async Task<IEnumerable<Payroll>> GetPayrollsByPeriodIdAsync(int periodId)
        {
            return await _payrollRepository.GetPayrollsByPeriodIdAsync(periodId);
        }

        public async Task<IEnumerable<Payroll>> GetPayrollsByEmployeeIdAsync(int employeeId)
        {
            var periods = await _payrollRepository.GetAllPayrollPeriodsAsync();
            var payrolls = new List<Payroll>();

            foreach (var period in periods)
            {
                var payroll = await _payrollRepository.GetPayrollByEmployeeAndPeriodAsync(employeeId, period.PeriodId);
                if (payroll != null)
                    payrolls.Add(payroll);
            }

            return payrolls.OrderByDescending(p => p.PeriodId);
        }

        public async Task<IEnumerable<PayrollDetail>> GetPayrollDetailsAsync(int payrollId)
        {
            return await _payrollRepository.GetPayrollDetailsByPayrollIdAsync(payrollId);
        }

        public async Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetPayrollSummaryByPeriodAsync(periodId);
        }

        #endregion

        #region Employee Loans

        public async Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansAsync(int employeeId)
        {
            return await _payrollRepository.GetEmployeeLoansByEmployeeIdAsync(employeeId);
        }

        public async Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id)
        {
            return await _payrollRepository.GetEmployeeLoanByIdAsync(id);
        }

        public async Task<int> CreateEmployeeLoanAsync(EmployeeLoan entity)
        {
            if (entity.PrincipalAmount <= 0)
                throw new InvalidOperationException("Loan amount must be greater than zero.");

            if (entity.MonthlyInstallment <= 0)
                throw new InvalidOperationException("Monthly installment must be greater than zero.");

            if (entity.MonthlyInstallment > entity.PrincipalAmount)
                throw new InvalidOperationException("Monthly installment cannot exceed principal amount.");

            entity.RemainingBalance = entity.PrincipalAmount;
            entity.Status = "Active";
            entity.CreatedDate = DateTime.Now;

            return await _payrollRepository.AddEmployeeLoanAsync(entity);
        }

        public async Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity)
        {
            var existing = await _payrollRepository.GetEmployeeLoanByIdAsync(entity.LoanId);
            if (existing == null)
                throw new ArgumentException($"Loan not found: {entity.LoanId}");

            if (existing.Status == "Closed")
                throw new InvalidOperationException("Cannot update a closed loan.");

            // If principal amount changed, update remaining balance
            if (entity.PrincipalAmount != existing.PrincipalAmount)
            {
                entity.RemainingBalance = entity.PrincipalAmount - (existing.PrincipalAmount - existing.RemainingBalance);
            }

            return await _payrollRepository.UpdateEmployeeLoanAsync(entity);
        }

        public async Task<bool> DeleteEmployeeLoanAsync(int id)
        {
            var loan = await _payrollRepository.GetEmployeeLoanByIdAsync(id);
            if (loan == null)
                return false;

            if (loan.RemainingBalance < loan.PrincipalAmount)
                throw new InvalidOperationException("Cannot delete a loan that has been partially paid.");

            return await _payrollRepository.DeleteEmployeeLoanAsync(id);
        }

        public async Task<decimal> GetActiveLoanDeductionAsync(int employeeId)
        {
            var loans = await _payrollRepository.GetActiveEmployeeLoansAsync(employeeId);
            return loans.Sum(l => Math.Min(l.MonthlyInstallment, l.RemainingBalance));
        }

        #endregion

        #region Salary Payments

        public async Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByPayrollIdAsync(int payrollId)
        {
            return await _payrollRepository.GetSalaryPaymentsByPayrollIdAsync(payrollId);
        }

        public async Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id)
        {
            return await _payrollRepository.GetSalaryPaymentByIdAsync(id);
        }

        public async Task<int> CreateSalaryPaymentAsync(SalaryPayment entity)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            if (entity.Amount <= 0)
                throw new InvalidOperationException("Payment amount must be greater than zero.");

            entity.Status = "Pending";
            return await _payrollRepository.AddSalaryPaymentAsync(entity);
        }

        //public async Task<bool> ProcessSalaryPaymentAsync(int payrollId, SalaryPaymentRequest request)
        //{
        //    using (var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled))
        //    {
        //        try
        //        {
        //            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
        //            if (payroll == null)
        //                throw new ArgumentException($"Payroll not found: {payrollId}");

        //            if (payroll.Status != "Approved")
        //                throw new InvalidOperationException($"Cannot pay payroll in '{payroll.Status}' status.");

        //            // Create payment record
        //            var payment = new SalaryPayment
        //            {
        //                PayrollId = payrollId,
        //                PaymentMethod = request.PaymentMethod,
        //                PaymentDate = request.PaymentDate,
        //                PaymentReference = request.PaymentReference,
        //                Amount = request.Amount,
        //                Status = "Paid",
        //                CreatedBy = request.CreatedBy,
        //                CreatedDate = DateTime.Now
        //            };

        //            await _payrollRepository.AddSalaryPaymentAsync(payment);

        //            // Update payroll status
        //            payroll.Status = "Paid";
        //            await _payrollRepository.UpdatePayrollAsync(payroll);

        //            // Post accounting entry for payment
        //            await PostSalaryPaymentAccountingAsync(payment);

        //            // Add audit trail
        //            await _payrollRepository.AddAuditTrailAsync(new PayrollAuditTrail
        //            {
        //                PayrollId = payrollId,
        //                Action = "Paid",
        //                FromStatus = "Approved",
        //                ToStatus = "Paid",
        //                PerformedBy = request.CreatedBy,
        //                Remarks = $"Salary paid via {request.PaymentMethod}"
        //            });

        //            scope.Complete();
        //            _logger.Info($"Salary payment processed for payroll {payrollId}");
        //            return true;
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.Error($"Error processing salary payment for payroll {payrollId}", ex);
        //            throw;
        //        }
        //    }
        //}
        //public async Task<bool> ProcessSalaryPaymentAsync(int payrollId, SalaryPaymentRequest request)
        //{
        //    try
        //    {
        //        var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
        //        if (payroll == null)
        //            throw new ArgumentException($"Payroll not found: {payrollId}");

        //        if (payroll.Status != "Approved")
        //            throw new InvalidOperationException($"Cannot pay payroll in '{payroll.Status}' status.");

        //        // Create payment record
        //        var payment = new SalaryPayment
        //        {
        //            PayrollId = payrollId,
        //            PaymentMethod = request.PaymentMethod,
        //            PaymentDate = request.PaymentDate,
        //            PaymentReference = request.PaymentReference,
        //            Amount = request.Amount,
        //            Status = "Paid",
        //            CreatedBy = request.CreatedBy,
        //            CreatedDate = DateTime.Now
        //        };

        //        // Add audit trail
        //        var audit = new PayrollAuditTrail
        //        {
        //            PayrollId = payrollId,
        //            Action = "Paid",
        //            FromStatus = "Approved",
        //            ToStatus = "Paid",
        //            PerformedBy = request.CreatedBy,
        //            Remarks = $"Salary paid via {request.PaymentMethod}"
        //        };

        //        // Process all in one transaction using repository
        //        var result = await _payrollRepository.ProcessSalaryPaymentTransactionAsync(payment, payroll, audit);

        //        if (result)
        //        {
        //            // Post accounting entry for payment
        //            await PostSalaryPaymentAccountingAsync(payment);
        //            _logger.Info($"Salary payment processed for payroll {payrollId}");
        //        }

        //        return result;
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error processing salary payment for payroll {payrollId}", ex);
        //        throw;
        //    }
        //}

        private async Task<bool> PostSalaryPaymentAccountingAsync(SalaryPayment payment)
        {
            try
            {
                var payroll = await _payrollRepository.GetPayrollByIdAsync(payment.PayrollId);
                if (payroll == null)
                    return false;

                // Debit: Salary Payable
                var salaryPayableHead = await _accountRepository.GetAccountHeadByNameAndTypeAsync("Salary Payable", 4);

                // Credit: Bank/Cash
                var bankHead = await _accountRepository.GetAccountHeadByNameAndTypeAsync("Bank", 1);

                if (salaryPayableHead != null && bankHead != null)
                {
                    // Create transaction
                  //  _logger.Info($"Salary payment accounting entry posted for payment {payment.PaymentId}");
                    return true;
                }

                return true;
            }
            catch (Exception ex)
            {
               // _logger.Error($"Error posting salary payment accounting for payment {payment.PaymentId}", ex);
                return false;
            }
        }

        public async Task<bool> UpdateSalaryPaymentStatusAsync(int paymentId, string status)
        {
            if (LegacyWorkflowDisabled) throw LegacyWorkflowError();
            var payment = await _payrollRepository.GetSalaryPaymentByIdAsync(paymentId);
            if (payment == null)
                throw new ArgumentException($"Payment not found: {paymentId}");

            payment.Status = status;
            return await _payrollRepository.UpdateSalaryPaymentAsync(payment);
        }

        #endregion

        #region Reports

        public async Task<byte[]> GeneratePayslipAsync(int payrollId)
        {
            // This would generate a PDF payslip
            // Implementation would use a PDF library like Rotativa or iTextSharp
           // _logger.Info($"Generating payslip for payroll {payrollId}");
            return new byte[0];
        }

        public async Task<byte[]> GenerateSalarySheetAsync(int periodId)
        {
          //  _logger.Info($"Generating salary sheet for period {periodId}");
            return new byte[0];
        }

        public async Task<byte[]> GenerateDepartmentSummaryAsync(int periodId)
        {
          //  _logger.Info($"Generating department summary for period {periodId}");
            return new byte[0];
        }

        public async Task<byte[]> GenerateTaxReportAsync(int periodId)
        {
           // _logger.Info($"Generating tax report for period {periodId}");
            return new byte[0];
        }

        public async Task<byte[]> GenerateBankTransferFileAsync(int periodId)
        {
           // _logger.Info($"Generating bank transfer file for period {periodId}");
            return new byte[0];
        }

        #endregion

        #region Audit

        public async Task<IEnumerable<PayrollAuditTrail>> GetAuditTrailsAsync(int payrollId)
        {
            return await _payrollRepository.GetAuditTrailsByPayrollIdAsync(payrollId);
        }

        #endregion

        #region Phase 2 - Overtime & Bonus

        public async Task<int> AddOvertimeEntryAsync(OvertimeEntry entity)
        {
            if (entity.OvertimeHours <= 0)
                throw new InvalidOperationException("Overtime hours must be greater than zero.");

            if (entity.OvertimeRate <= 0)
                throw new InvalidOperationException("Overtime rate must be greater than zero.");

            entity.Amount = entity.OvertimeHours * entity.OvertimeRate;
            return await _payrollRepository.AddOvertimeEntryAsync(entity);
        }

        public async Task<bool> UpdateOvertimeEntryAsync(OvertimeEntry entity)
        {
            if (entity.OvertimeHours <= 0)
                throw new InvalidOperationException("Overtime hours must be greater than zero.");

            if (entity.OvertimeRate <= 0)
                throw new InvalidOperationException("Overtime rate must be greater than zero.");

            entity.Amount = entity.OvertimeHours * entity.OvertimeRate;
            return await _payrollRepository.UpdateOvertimeEntryAsync(entity);
        }

        public async Task<bool> DeleteOvertimeEntryAsync(int id)
        {
            return await _payrollRepository.DeleteOvertimeEntryAsync(id);
        }

        public async Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetOvertimeEntriesByPeriodAsync(periodId);
        }

        public async Task<int> AddBonusEntryAsync(BonusEntry entity)
        {
            if (entity.Amount <= 0)
                throw new InvalidOperationException("Bonus amount must be greater than zero.");

            return await _payrollRepository.AddBonusEntryAsync(entity);
        }

        public async Task<bool> UpdateBonusEntryAsync(BonusEntry entity)
        {
            if (entity.Amount <= 0)
                throw new InvalidOperationException("Bonus amount must be greater than zero.");

            return await _payrollRepository.UpdateBonusEntryAsync(entity);
        }

        public async Task<bool> DeleteBonusEntryAsync(int id)
        {
            return await _payrollRepository.DeleteBonusEntryAsync(id);
        }

        public async Task<IEnumerable<BonusEntry>> GetBonusEntriesByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetBonusEntriesByPeriodAsync(periodId);
        }

        #endregion

    }
}