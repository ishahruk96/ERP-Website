using ERP.Common.Models;
using ERP.Common.ViewModels;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;


namespace ERP.Service.Implementations
{
    /// <summary>
    /// Payroll and salary payment cycle.
    ///   Draft -(preparer submits)-> PendingReview -(reviewer)-> PendingApproval -(approver, posts accrual journal)-> Approved
    ///   Approved -(payments)-> PartiallyPaid -> Paid          PendingReview / PendingApproval -(reject)-> Rejected
    /// Segregation of duties: the preparer can not review or approve, the reviewer can not approve.
    /// </summary>
    public class PayrollService : IPayrollService
    {
        private readonly IPayrollRepository _payrollRepository;
        private readonly IAccountRepository _accountRepository;
        private readonly IHRRepository _hrRepository;
        private readonly IPostingService _postingService;
        private readonly IAuditService _audit;

        private const string UnpaidLeaveComponent = "Unpaid Leave Deduction";
        private const string AbsenceComponent = "Absence Deduction";

        public PayrollService(
            IPayrollRepository payrollRepository,
            IAccountRepository accountRepository,
            IHRRepository hrRepository,
            IPostingService postingService,
            IAuditService audit)
        {
            _payrollRepository = payrollRepository;
            _accountRepository = accountRepository;
            _hrRepository = hrRepository;
            _postingService = postingService;
            _audit = audit;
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

            var id = await _payrollRepository.AddSalaryComponentAsync(entity);
            await _audit.LogAsync(AuditModules.Payroll, "SalaryComponentCreated", "SalaryComponent", id, $"Salary component '{entity.Name}' created", null, entity);
            return id;
        }

        public async Task<bool> UpdateSalaryComponentAsync(SalaryComponent entity)
        {
            if (await _payrollRepository.ComponentNameExistsAsync(entity.Name, entity.ComponentId))
                throw new InvalidOperationException($"Component '{entity.Name}' already exists.");

            var old = await _payrollRepository.GetSalaryComponentByIdAsync(entity.ComponentId);
            var ok = await _payrollRepository.UpdateSalaryComponentAsync(entity);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "SalaryComponentUpdated", "SalaryComponent", entity.ComponentId, $"Salary component '{entity.Name}' updated", old, entity);
            return ok;
        }

        public async Task<bool> DeleteSalaryComponentAsync(int id)
        {
            var old = await _payrollRepository.GetSalaryComponentByIdAsync(id);
            var ok = await _payrollRepository.DeleteSalaryComponentAsync(id);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "SalaryComponentDeleted", "SalaryComponent", id, $"Salary component '{old?.Name}' deleted", old, null);
            return ok;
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

        public async Task<IEnumerable<EmployeeSalaryStructure>> GetSalaryStructureHistoryAsync(int employeeId)
        {
            return await _payrollRepository.GetSalaryStructureHistoryAsync(employeeId);
        }

        /// <summary>
        /// Assigns a salary structure revision. Only components with an amount are saved (the form posts every
        /// component), a component can appear once, there must be at least one earning, and a revision may not
        /// change a payroll that was already approved / posted.
        /// </summary>
        public async Task<bool> AssignSalaryStructureAsync(EmployeeSalaryStructureRequest request)
        {
            if (request == null || request.EmployeeId <= 0)
                throw new InvalidOperationException("Select an employee.");
            if (request.EffectiveFrom == default(DateTime))
                throw new InvalidOperationException("Effective date is required.");

            var employee = await _hrRepository.GetEmployeeByIdAsync(request.EmployeeId);
            if (employee == null)
                throw new InvalidOperationException("Employee not found.");
            if (employee.HireDate.HasValue && request.EffectiveFrom.Date < employee.HireDate.Value.Date)
                throw new InvalidOperationException($"Effective date {request.EffectiveFrom:dd MMM yyyy} is before the joining date {employee.HireDate:dd MMM yyyy}.");
            if (employee.TerminationDate.HasValue && request.EffectiveFrom.Date > employee.TerminationDate.Value.Date)
                throw new InvalidOperationException($"Employee left on {employee.TerminationDate:dd MMM yyyy}.");

            var lines = (request.Components ?? new List<SalaryComponentAmount>())
                .Where(c => c != null && c.ComponentId > 0 && c.Amount != 0)
                .ToList();
            if (lines.Any(c => c.Amount < 0))
                throw new InvalidOperationException("Component amounts can not be negative.");
            if (lines.Any(c => c.Amount > 100000000m))
                throw new InvalidOperationException("A component amount is unrealistically large. Check the figures.");
            if (!lines.Any())
                throw new InvalidOperationException("Enter an amount for at least one salary component.");
            var duplicate = lines.GroupBy(c => c.ComponentId).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                throw new InvalidOperationException("The same salary component was entered more than once.");

            var components = (await _payrollRepository.GetAllSalaryComponentsAsync()).ToDictionary(c => c.ComponentId);
            if (lines.Any(l => !components.ContainsKey(l.ComponentId)))
                throw new InvalidOperationException("Unknown salary component.");
            if (!lines.Any(l => components[l.ComponentId].ComponentType == "Earning"))
                throw new InvalidOperationException("A salary structure needs at least one earning component.");
            var earnings = lines.Where(l => components[l.ComponentId].ComponentType == "Earning").Sum(l => l.Amount);
            var deductions = lines.Where(l => components[l.ComponentId].ComponentType != "Earning").Sum(l => l.Amount);
            if (deductions > earnings)
                throw new InvalidOperationException($"Structure deductions ({deductions:N2}) exceed earnings ({earnings:N2}).");

            // A revision may not reach back into a posted payroll
            var posted = (await _payrollRepository.GetPaymentStatusRowsAsync(new PayrollStatusFilter { EmployeeId = request.EmployeeId }))
                .Where(p => PayrollStatuses.Posted.Contains(p.Status) && p.PeriodEnd.Date >= request.EffectiveFrom.Date)
                .OrderBy(p => p.PeriodStart)
                .FirstOrDefault();
            if (posted != null)
                throw new InvalidOperationException(
                    $"Payroll '{posted.PeriodName}' is already approved with the current salary. A revision must start after {posted.PeriodEnd:dd MMM yyyy}.");

            var before = (await _payrollRepository.GetEmployeeSalaryStructuresByEmployeeAndDateAsync(request.EmployeeId, request.EffectiveFrom))
                .Select(s => new { s.ComponentName, s.Amount, s.EffectiveFrom }).ToList();

            await _payrollRepository.DeactivateOldStructuresAsync(request.EmployeeId, request.EffectiveFrom);

            var structures = lines.Select(c => new EmployeeSalaryStructure
            {
                EmployeeId = request.EmployeeId,
                ComponentId = c.ComponentId,
                Amount = Math.Round(c.Amount, 2),
                EffectiveFrom = request.EffectiveFrom.Date,
                EffectiveTo = null,
                IsActive = true
            }).ToList();

            var result = await _payrollRepository.AddEmployeeSalaryStructuresBulkAsync(structures);

            await _audit.LogAsync(AuditModules.HR, "SalaryStructureAssigned", "Employee", request.EmployeeId,
                $"Salary structure effective {request.EffectiveFrom:yyyy-MM-dd} for {employee.FirstName} {employee.LastName}: earnings {earnings:N2}, deductions {deductions:N2}",
                before, lines.Select(l => new { Component = components[l.ComponentId].Name, l.Amount }));
            return result;
        }

        public async Task<bool> UpdateSalaryStructureAsync(EmployeeSalaryStructure entity)
        {
            if (entity.Amount < 0)
                throw new InvalidOperationException("Amount can not be negative.");
            var old = await _payrollRepository.GetEmployeeSalaryStructureByIdAsync(entity.Id);
            var ok = await _payrollRepository.UpdateEmployeeSalaryStructureAsync(entity);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "SalaryStructureUpdated", "Employee", entity.EmployeeId, "Salary structure line updated", old, entity);
            return ok;
        }

        public async Task<bool> DeleteSalaryStructureAsync(int id)
        {
            var old = await _payrollRepository.GetEmployeeSalaryStructureByIdAsync(id);
            var ok = await _payrollRepository.DeleteEmployeeSalaryStructureAsync(id);
            if (ok && old != null)
                await _audit.LogAsync(AuditModules.HR, "SalaryStructureRemoved", "Employee", old.EmployeeId, "Salary structure line removed", old, null);
            return ok;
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
                viewModel.Components.Add(new SalaryComponentDetailViewModel
                {
                    ComponentId = structure.ComponentId,
                    ComponentName = structure.ComponentName,
                    ComponentType = structure.ComponentType,
                    Amount = structure.Amount,
                    IsTaxable = structure.IsTaxable
                });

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

        /// <summary>
        /// Period label derived from its dates, e.g. "January 2027" for 1-31 Jan, otherwise "01 Jan 2027 - 12 Feb 2027".
        /// (A free-text name let a period dated 1 Jan - 12 Feb be labelled "August 2027".)
        /// </summary>
        public static string BuildPeriodName(DateTime start, DateTime end)
        {
            var c = CultureInfo.InvariantCulture;
            if (start.Day == 1 && end.Date == start.AddMonths(1).AddDays(-1).Date)
                return start.ToString("MMMM yyyy", c);
            return $"{start.ToString("dd MMM yyyy", c)} - {end.ToString("dd MMM yyyy", c)}";
        }

        private static void ValidatePeriodDates(PayrollPeriod p)
        {
            if (p.StartDate == default(DateTime) || p.EndDate == default(DateTime))
                throw new InvalidOperationException("Start and end date are required.");
            if (p.EndDate.Date < p.StartDate.Date)
                throw new InvalidOperationException("End date can not be before the start date.");
            if ((p.EndDate.Date - p.StartDate.Date).TotalDays + 1 > 31)
                throw new InvalidOperationException("A payroll period can not be longer than one month (31 days).");
        }

        public async Task<int> CreatePayrollPeriodAsync(PayrollPeriod entity)
        {
            ValidatePeriodDates(entity);
            if (await _payrollRepository.IsPeriodOverlappingAsync(entity.StartDate, entity.EndDate))
                throw new InvalidOperationException("Payroll period overlaps with an existing period.");

            entity.Name = BuildPeriodName(entity.StartDate, entity.EndDate);
            entity.Status = "Draft";
            var id = await _payrollRepository.AddPayrollPeriodAsync(entity);
            await _audit.LogAsync(AuditModules.Payroll, "PeriodCreated", "PayrollPeriod", id, $"Payroll period '{entity.Name}' created", null, entity);
            return id;
        }

        public async Task<bool> UpdatePayrollPeriodAsync(PayrollPeriod entity)
        {
            var existing = await _payrollRepository.GetPayrollPeriodByIdAsync(entity.PeriodId);
            if (existing == null)
                throw new ArgumentException($"Payroll period not found: {entity.PeriodId}");

            ValidatePeriodDates(entity);

            var datesChanged = existing.StartDate.Date != entity.StartDate.Date || existing.EndDate.Date != entity.EndDate.Date;
            if (datesChanged && (await _payrollRepository.GetPayrollsByPeriodIdAsync(entity.PeriodId)).Any())
                throw new InvalidOperationException("Dates can not be changed after payroll was generated for the period.");

            if (existing.Status != "Draft" && entity.Status != existing.Status)
                throw new InvalidOperationException($"Cannot modify period in '{existing.Status}' status.");

            if (await _payrollRepository.IsPeriodOverlappingAsync(entity.StartDate, entity.EndDate, entity.PeriodId))
                throw new InvalidOperationException("Payroll period overlaps with an existing period.");

            entity.Name = BuildPeriodName(entity.StartDate, entity.EndDate);
            var ok = await _payrollRepository.UpdatePayrollPeriodAsync(entity);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "PeriodUpdated", "PayrollPeriod", entity.PeriodId, $"Payroll period '{entity.Name}' updated", existing, entity);
            return ok;
        }

        public async Task<bool> DeletePayrollPeriodAsync(int id)
        {
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(id);
            if (period == null)
                return false;

            if (period.Status != "Draft")
                throw new InvalidOperationException($"Cannot delete period in '{period.Status}' status.");

            var ok = await _payrollRepository.DeletePayrollPeriodAsync(id);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "PeriodDeleted", "PayrollPeriod", id, $"Payroll period '{period.Name}' deleted", period, null);
            return ok;
        }

        public async Task<bool> IsPeriodOverlappingAsync(DateTime startDate, DateTime endDate, int? excludeId = null)
        {
            return await _payrollRepository.IsPeriodOverlappingAsync(startDate, endDate, excludeId);
        }

        #endregion

        #region Payroll Generation

        // Not posted to accounting yet (incl. the pre-script-04 status names): may be regenerated.
        private static readonly string[] RegenerableStatuses = PayrollStatuses.Unposted.Concat(new[] { "Generated", "Reviewed" }).ToArray();

        private static bool IsEmployedDuring(Employee e, DateTime start, DateTime end)
        {
            if (e.HireDate.HasValue && e.HireDate.Value.Date > end.Date) return false;
            if (e.TerminationDate.HasValue && e.TerminationDate.Value.Date < start.Date) return false;
            return e.IsActive || e.TerminationDate.HasValue;
        }

        public async Task<GeneratePayrollResult> GeneratePayrollAsync(int periodId, List<int> employeeIds = null, Guid? preparedBy = null)
        {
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

                if (period.IsLocked)
                {
                    result.Success = false;
                    result.Message = "Payroll period is locked.";
                    return result;
                }

                // Employees employed for at least one day of the period (joiners and leavers are prorated)
                List<Employee> employees;
                if (employeeIds != null && employeeIds.Any())
                {
                    employees = (await _hrRepository.GetEmployeesByIdsAsync(employeeIds)).ToList();
                    foreach (var e in employees.Where(e => !IsEmployedDuring(e, period.StartDate, period.EndDate)).ToList())
                    {
                        result.Errors.Add($"{e.EmployeeCode} {e.FirstName} {e.LastName}: not employed in this period (joined {e.HireDate:dd MMM yyyy}, left {e.TerminationDate:dd MMM yyyy}, active {e.IsActive}).");
                        employees.Remove(e);
                    }
                }
                else
                {
                    employees = (await _payrollRepository.GetEligibleEmployeesForPeriodAsync(period.StartDate, period.EndDate)).ToList();
                }

                if (!employees.Any())
                {
                    result.Success = false;
                    result.Message = "No employees were employed in this period.";
                    return result;
                }

                // Existing payrolls: unposted ones are replaced, approved / paid ones are kept untouched
                var existingPayrolls = (await _payrollRepository.GetPayrollsByPeriodIdAsync(periodId)).ToList();
                var lockedEmployees = new HashSet<int>(existingPayrolls
                    .Where(p => !RegenerableStatuses.Contains(p.Status))
                    .Select(p => p.EmployeeId));

                foreach (var payroll in existingPayrolls.Where(p => RegenerableStatuses.Contains(p.Status)
                                                                    && employees.Any(e => e.EmployeeID == p.EmployeeId)))
                {
                    await _payrollRepository.DeletePayrollAsync(payroll.PayrollId);
                }

                // Variable pay entered for this period (only approved entries are paid)
                var overtime = (await _payrollRepository.GetOvertimeEntriesByPeriodAsync(periodId)).Where(o => o.IsApproved).ToList();
                var bonuses = (await _payrollRepository.GetBonusEntriesByPeriodAsync(periodId)).Where(b => b.IsApproved).ToList();

                int generatedCount = 0, failedCount = 0, skippedCount = 0;

                foreach (var employee in employees)
                {
                    if (lockedEmployees.Contains(employee.EmployeeID))
                    {
                        skippedCount++;
                        continue;
                    }

                    try
                    {
                        await GeneratePayrollForEmployeeAsync(periodId, employee, period,
                            overtime.Where(o => o.EmployeeId == employee.EmployeeID).ToList(),
                            bonuses.Where(b => b.EmployeeId == employee.EmployeeID).ToList(),
                            preparedBy);
                        generatedCount++;
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        result.Errors.Add($"{employee.EmployeeCode} {employee.FirstName} {employee.LastName}: {ex.Message}");
                    }
                }

                if (period.Status == "Draft" || period.Status == "Paid")
                {
                    period.Status = "Generated";
                    await _payrollRepository.UpdatePayrollPeriodAsync(period);
                }

                result.Success = true;
                result.Message = $"Payroll generated as Draft: {generatedCount} employee(s) processed, {failedCount} failed"
                                 + (skippedCount > 0 ? $", {skippedCount} skipped (already approved / paid)." : ".")
                                 + " Check the exception report, then submit for review.";
                result.GeneratedCount = generatedCount;
                result.FailedCount = failedCount;

                await _audit.LogAsync(AuditModules.Payroll, "PayrollGenerated", "PayrollPeriod", periodId,
                    $"Payroll generated for '{period.Name}': {generatedCount} generated, {failedCount} failed, {skippedCount} skipped",
                    null, new { generatedCount, failedCount, skippedCount, result.Errors });
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = $"Error generating payroll: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// Calculates one employee's payroll:
        ///   earnings   = salary structure earnings (prorated for joining / leaving date) + approved overtime + approved bonus
        ///   deductions = salary structure deductions + loan installments + unpaid leave + unexcused absence
        /// Loan balances are NOT reduced here; installments are recorded once when the payroll is approved.
        /// </summary>
        private async Task GeneratePayrollForEmployeeAsync(int periodId, Employee employee, PayrollPeriod period,
            List<OvertimeEntry> overtime, List<BonusEntry> bonuses, Guid? preparedBy)
        {
            var employeeId = employee.EmployeeID;

            // Days employed inside the period
            var from = period.StartDate.Date;
            var to = period.EndDate.Date;
            if (employee.HireDate.HasValue && employee.HireDate.Value.Date > from) from = employee.HireDate.Value.Date;
            if (employee.TerminationDate.HasValue && employee.TerminationDate.Value.Date < to) to = employee.TerminationDate.Value.Date;
            if (to < from)
                throw new InvalidOperationException("Not employed in this period.");

            // Structure effective on the last employed day of the period
            var structures = (await _payrollRepository.GetEmployeeSalaryStructuresByEmployeeAndDateAsync(employeeId, to)).ToList();
            if (!structures.Any())
                throw new InvalidOperationException($"No salary structure effective on {to:dd MMM yyyy}.");
            var dup = structures.GroupBy(s => s.ComponentId).FirstOrDefault(g => g.Count() > 1);
            if (dup != null)
                throw new InvalidOperationException($"Component '{dup.First().ComponentName}' appears {dup.Count()} times in the salary structure. Re-assign the structure.");

            var periodDays = (decimal)((period.EndDate.Date - period.StartDate.Date).TotalDays + 1);
            var workedDays = (decimal)((to - from).TotalDays + 1);
            var workedFactor = workedDays >= periodDays ? 1m : workedDays / periodDays;
            var prorationNote = workedFactor < 1m ? $"Prorated {workedDays:0}/{periodDays:0} days" : null;

            var payroll = new Payroll
            {
                PeriodId = periodId,
                EmployeeId = employeeId,
                Status = PayrollStatuses.Draft,
                GeneratedOn = DateTime.Now,
                CreatedBy = preparedBy,
                PayrollDetails = new List<PayrollDetail>()
            };

            decimal grossSalary = 0;
            decimal totalDeductions = 0;

            foreach (var structure in structures)
            {
                var amount = Math.Round(structure.Amount * workedFactor, 2);
                if (amount == 0) continue;
                payroll.PayrollDetails.Add(new PayrollDetail
                {
                    ComponentId = structure.ComponentId,
                    ComponentType = structure.ComponentType,
                    Amount = amount,
                    IsManual = false,
                    Reference = prorationNote
                });

                if (structure.ComponentType == "Earning")
                    grossSalary += amount;
                else
                    totalDeductions += amount;
            }

            if (overtime.Any())
            {
                var otComponent = await GetOrCreateSystemComponentAsync("Overtime", "Earning");
                foreach (var ot in overtime)
                {
                    var amount = ot.Amount > 0 ? ot.Amount : Math.Round(ot.OvertimeHours * ot.OvertimeRate, 2);
                    if (amount <= 0) continue;
                    payroll.PayrollDetails.Add(new PayrollDetail
                    {
                        ComponentId = otComponent.ComponentId,
                        ComponentType = "Earning",
                        Amount = amount,
                        Reference = $"OT-{ot.OvertimeId} ({ot.OvertimeHours:0.##}h)"
                    });
                    grossSalary += amount;
                }
            }

            if (bonuses.Any())
            {
                var bonusComponent = await GetOrCreateSystemComponentAsync("Bonus", "Earning");
                foreach (var b in bonuses.Where(b => b.Amount > 0))
                {
                    payroll.PayrollDetails.Add(new PayrollDetail
                    {
                        ComponentId = bonusComponent.ComponentId,
                        ComponentType = "Earning",
                        Amount = b.Amount,
                        Reference = $"BONUS-{b.BonusId} {b.BonusType}"
                    });
                    grossSalary += b.Amount;
                }
            }

            // Daily rate based on the basic salary component when present, otherwise on fixed earnings
            var basis = structures.Where(s => s.ComponentType == "Earning"
                                              && (s.ComponentName ?? "").IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0)
                                  .Sum(s => s.Amount);
            if (basis == 0)
                basis = structures.Where(s => s.ComponentType == "Earning").Sum(s => s.Amount);
            var dailyRate = basis / periodDays;

            // Unpaid leave (approved HR leave requests of an unpaid leave type)
            var unpaidDays = await _payrollRepository.GetUnpaidLeaveDaysAsync(employeeId, from, to);
            if (unpaidDays > 0)
            {
                var leaveDeduction = Math.Round(dailyRate * unpaidDays, 2);
                if (leaveDeduction > 0)
                {
                    var leaveComponent = await GetOrCreateSystemComponentAsync(UnpaidLeaveComponent, "Deduction");
                    payroll.PayrollDetails.Add(new PayrollDetail
                    {
                        ComponentId = leaveComponent.ComponentId,
                        ComponentType = "Deduction",
                        Amount = leaveDeduction,
                        Reference = $"{unpaidDays:0.#} unpaid leave day(s)"
                    });
                    totalDeductions += leaveDeduction;
                }
            }

            // Absences recorded in attendance that are not covered by a leave or holiday
            var absentDays = await _payrollRepository.GetAbsentDaysAsync(employeeId, from, to);
            if (absentDays > 0)
            {
                var absenceDeduction = Math.Round(dailyRate * absentDays, 2);
                if (absenceDeduction > 0)
                {
                    var absenceComponent = await GetOrCreateSystemComponentAsync(AbsenceComponent, "Deduction");
                    payroll.PayrollDetails.Add(new PayrollDetail
                    {
                        ComponentId = absenceComponent.ComponentId,
                        ComponentType = "Deduction",
                        Amount = absenceDeduction,
                        Reference = $"{absentDays:0.#} absent day(s)"
                    });
                    totalDeductions += absenceDeduction;
                }
            }

            // Loan / advance installments of approved (active) loans; the balance is reduced on approval
            var loans = await _payrollRepository.GetActiveEmployeeLoansAsync(employeeId);
            foreach (var loan in loans)
            {
                if (loan.RemainingBalance > 0 && loan.StartDate.Date <= period.EndDate.Date)
                {
                    var installment = Math.Min(loan.MonthlyInstallment, loan.RemainingBalance);
                    var loanComponent = await GetOrCreateLoanComponentAsync();

                    payroll.PayrollDetails.Add(new PayrollDetail
                    {
                        ComponentId = loanComponent.ComponentId,
                        ComponentType = "Deduction",
                        Amount = installment,
                        IsManual = false,
                        Reference = $"Loan-{loan.LoanId}"
                    });
                    totalDeductions += installment;
                }
            }

            payroll.GrossSalary = Math.Round(grossSalary, 2);
            payroll.TotalDeduction = Math.Round(totalDeductions, 2);
            payroll.NetSalary = payroll.GrossSalary - payroll.TotalDeduction;

            if (payroll.NetSalary < 0)
                throw new InvalidOperationException($"Deductions ({payroll.TotalDeduction:N2}) exceed gross salary ({payroll.GrossSalary:N2}).");

            var payrollId = await _payrollRepository.AddPayrollAsync(payroll);

            foreach (var detail in payroll.PayrollDetails)
                detail.PayrollId = payrollId;
            await _payrollRepository.AddPayrollDetailsBulkAsync(payroll.PayrollDetails);
        }

        private async Task<SalaryComponent> GetOrCreateLoanComponentAsync()
        {
            var components = await _payrollRepository.GetSalaryComponentsByTypeAsync("Deduction");
            var loanComponent = components.FirstOrDefault(c => c.Name.Contains("Loan"));

            if (loanComponent == null)
            {
                loanComponent = new SalaryComponent
                {
                    Name = "Loan Installment",
                    ComponentType = "Deduction",
                    IsFixed = true,
                    IsTaxable = false,
                    AccountHeadId = null, // posted to the PAYROLL_EMPLOYEE_LOAN posting account
                    IsActive = true
                };
                loanComponent.ComponentId = await _payrollRepository.AddSalaryComponentAsync(loanComponent);
            }

            return loanComponent;
        }

        private async Task<SalaryComponent> GetOrCreateSystemComponentAsync(string name, string componentType)
        {
            var components = await _payrollRepository.GetSalaryComponentsByTypeAsync(componentType);
            var component = components.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (component != null)
                return component;

            component = new SalaryComponent
            {
                Name = name,
                ComponentType = componentType,
                IsFixed = false,
                IsTaxable = componentType == "Earning",
                IsActive = true
            };
            component.ComponentId = await _payrollRepository.AddSalaryComponentAsync(component);
            return component;
        }

        public async Task<bool> RegeneratePayrollAsync(int periodId)
        {
            return await RegeneratePayrollAsync(periodId, null);
        }

        public async Task<bool> RegeneratePayrollAsync(int periodId, Guid? preparedBy)
        {
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
                throw new ArgumentException($"Payroll period not found: {periodId}");

            // GeneratePayrollAsync replaces unposted payrolls and keeps approved / paid ones.
            var result = await GeneratePayrollAsync(periodId, null, preparedBy);
            if (!result.Success)
                throw new InvalidOperationException(result.Message);
            return true;
        }

        public async Task<bool> LockPayrollPeriodAsync(int periodId)
        {
            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
                throw new ArgumentException($"Payroll period not found: {periodId}");

            if (period.Status == "Paid")
                throw new InvalidOperationException("Cannot lock a paid period.");

            period.IsLocked = true;
            var ok = await _payrollRepository.UpdatePayrollPeriodAsync(period);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "PeriodLocked", "PayrollPeriod", periodId, $"Payroll period '{period.Name}' locked");
            return ok;
        }

        #endregion

        #region Payroll Workflow

        private async Task<Payroll> RequirePayrollAsync(int payrollId)
        {
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                throw new ArgumentException($"Payroll not found: {payrollId}");
            return payroll;
        }

        /// <summary>Errors from the exception report that concern this payroll (they block submission and approval).</summary>
        private async Task EnsureNoBlockingExceptionsAsync(Payroll payroll)
        {
            var errors = (await _payrollRepository.GetPayrollExceptionsAsync(payroll.PeriodId))
                .Where(x => x.Severity == "Error" && (x.PayrollId == payroll.PayrollId || (x.PayrollId == null && x.EmployeeId == payroll.EmployeeId)))
                .Select(x => x.Message)
                .ToList();
            if (errors.Any())
                throw new InvalidOperationException("Payroll has blocking exceptions: " + string.Join(" ", errors));
        }

        public async Task<bool> SubmitPayrollAsync(int payrollId, Guid userId)
        {
            var payroll = await RequirePayrollAsync(payrollId);
            if (payroll.Status != PayrollStatuses.Draft && payroll.Status != PayrollStatuses.Rejected)
                throw new InvalidOperationException($"Only a draft or rejected payroll can be submitted (current: {payroll.StatusLabel}).");

            await EnsureNoBlockingExceptionsAsync(payroll);

            var ok = await _payrollRepository.TransitionPayrollStatusAsync(payrollId,
                new[] { PayrollStatuses.Draft, PayrollStatuses.Rejected }, PayrollStatuses.PendingReview, userId, "Submitted for review");
            if (!ok) throw new InvalidOperationException("Payroll status changed meanwhile. Reload the page.");
            await _audit.LogAsync(AuditModules.Payroll, "PayrollSubmitted", "Payroll", payrollId,
                $"Payroll of {payroll.EmployeeName} submitted for review (net {payroll.NetSalary:N2})", new { payroll.Status }, new { Status = PayrollStatuses.PendingReview });
            return true;
        }

        public async Task<bool> ReviewPayrollAsync(int payrollId, Guid reviewerId)
        {
            var payroll = await RequirePayrollAsync(payrollId);
            if (payroll.Status != PayrollStatuses.PendingReview)
                throw new InvalidOperationException($"Only a payroll pending review can be reviewed (current: {payroll.StatusLabel}).");
            if (reviewerId == payroll.CreatedBy || reviewerId == payroll.SubmittedBy)
                throw new InvalidOperationException("Segregation of duties: you prepared / submitted this payroll and can not review it.");

            var ok = await _payrollRepository.TransitionPayrollStatusAsync(payrollId,
                new[] { PayrollStatuses.PendingReview }, PayrollStatuses.PendingApproval, reviewerId, "Reviewed");
            if (!ok) throw new InvalidOperationException("Payroll status changed meanwhile. Reload the page.");
            await _audit.LogAsync(AuditModules.Payroll, "PayrollReviewed", "Payroll", payrollId,
                $"Payroll of {payroll.EmployeeName} reviewed", new { payroll.Status }, new { Status = PayrollStatuses.PendingApproval });
            return true;
        }

        /// <summary>
        /// Approves a payroll pending approval: posts the accrual journal (Dr salary expense / Cr salary payable,
        /// deduction liabilities and employee loans) and records loan installments - all in one transaction.
        /// </summary>
        public async Task<bool> ApprovePayrollAsync(int payrollId, Guid approverId)
        {
            var payroll = await RequirePayrollAsync(payrollId);
            if (payroll.Status != PayrollStatuses.PendingApproval)
                throw new InvalidOperationException($"Only a payroll pending approval can be approved (current: {payroll.StatusLabel}).");
            if (approverId == payroll.CreatedBy || approverId == payroll.SubmittedBy)
                throw new InvalidOperationException("Segregation of duties: you prepared this payroll and can not approve it.");
            if (approverId == payroll.ReviewedBy)
                throw new InvalidOperationException("Segregation of duties: you reviewed this payroll; another user must approve it.");

            await EnsureNoBlockingExceptionsAsync(payroll);

            var details = (await _payrollRepository.GetPayrollDetailsByPayrollIdAsync(payrollId)).ToList();
            var hasLoan = details.Any(d => (d.Reference ?? "").StartsWith("Loan-"));
            var keys = new List<string> { PostingKeys.PayrollSalaryExpense, PostingKeys.PayrollSalaryPayable };
            if (details.Any(d => d.ComponentType == "Deduction" && !(d.Reference ?? "").StartsWith("Loan-"))) keys.Add(PostingKeys.PayrollDeductionPayable);
            if (hasLoan) keys.Add(PostingKeys.PayrollEmployeeLoan);
            var problems = await _postingService.ValidateMappingsAsync(keys.ToArray());
            if (problems.Any())
                throw new InvalidOperationException("Payroll can not be approved until the posting setup is corrected (Account > Posting Setup): " + string.Join("; ", problems));

            var period = await _payrollRepository.GetPayrollPeriodByIdAsync(payroll.PeriodId);
            var journal = await BuildPayrollAccrualJournalAsync(payroll, details, period, approverId);

            var loanRecoveries = details
                .Where(d => d.ComponentType == "Deduction" && (d.Reference ?? "").StartsWith("Loan-"))
                .Select(d => new { LoanId = ParseLoanId(d.Reference), d.Amount })
                .Where(x => x.LoanId > 0)
                .GroupBy(x => x.LoanId)
                .Select(g => new KeyValuePair<int, decimal>(g.Key, g.Sum(x => x.Amount)))
                .ToList();

            var transactionId = await _payrollRepository.ApprovePayrollWithJournalAsync(payrollId, approverId, journal, loanRecoveries,
                new PayrollAuditTrail
                {
                    PayrollId = payrollId,
                    Action = "Approved",
                    FromStatus = PayrollStatuses.PendingApproval,
                    ToStatus = PayrollStatuses.Approved,
                    PerformedBy = approverId,
                    Remarks = $"Payroll approved and posted ({journal.ReferenceNumber})"
                });

            await _audit.LogAsync(AuditModules.Payroll, "PayrollApproved", "Payroll", payrollId,
                $"Payroll of {payroll.EmployeeName} approved; journal {journal.ReferenceNumber} (#{transactionId}) posted, net {payroll.NetSalary:N2}",
                new { payroll.Status }, new { Status = PayrollStatuses.Approved, TransactionId = transactionId, journal.Lines, LoanInstallments = loanRecoveries });
            return true;
        }

        private static int ParseLoanId(string reference)
        {
            int id;
            return int.TryParse((reference ?? "").Replace("Loan-", "").Trim(), out id) ? id : 0;
        }

        public async Task<bool> RejectPayrollAsync(int payrollId, Guid rejectorId, string remarks)
        {
            if (string.IsNullOrWhiteSpace(remarks))
                throw new InvalidOperationException("Enter the reason for rejecting the payroll.");

            var payroll = await RequirePayrollAsync(payrollId);
            if (payroll.Status != PayrollStatuses.PendingReview && payroll.Status != PayrollStatuses.PendingApproval)
                throw new InvalidOperationException($"Only a payroll pending review or approval can be rejected (current: {payroll.StatusLabel}).");

            var ok = await _payrollRepository.TransitionPayrollStatusAsync(payrollId,
                new[] { PayrollStatuses.PendingReview, PayrollStatuses.PendingApproval }, PayrollStatuses.Rejected, rejectorId, remarks);
            if (!ok) throw new InvalidOperationException("Payroll status changed meanwhile. Reload the page.");
            await _audit.LogAsync(AuditModules.Payroll, "PayrollRejected", "Payroll", payrollId,
                $"Payroll of {payroll.EmployeeName} rejected: {remarks}", new { payroll.Status }, new { Status = PayrollStatuses.Rejected, Reason = remarks });
            return true;
        }

        /// <summary>Applies submit / review / approve / reject to every payroll of a period that is in the right status.</summary>
        public async Task<BulkActionResult> BulkWorkflowAsync(int periodId, string action, Guid userId, string remarks)
        {
            var result = new BulkActionResult();
            string from;
            Func<int, Task<bool>> op;
            switch ((action ?? "").ToLowerInvariant())
            {
                case "submit": from = PayrollStatuses.Draft; op = id => SubmitPayrollAsync(id, userId); break;
                case "review": from = PayrollStatuses.PendingReview; op = id => ReviewPayrollAsync(id, userId); break;
                case "approve": from = PayrollStatuses.PendingApproval; op = id => ApprovePayrollAsync(id, userId); break;
                case "reject": from = null; op = id => RejectPayrollAsync(id, userId, remarks); break;
                default: throw new InvalidOperationException("Unknown action.");
            }

            var payrolls = (await _payrollRepository.GetPayrollsByPeriodIdAsync(periodId))
                .Where(p => from != null ? p.Status == from : (p.Status == PayrollStatuses.PendingReview || p.Status == PayrollStatuses.PendingApproval))
                .ToList();
            if (!payrolls.Any())
                throw new InvalidOperationException("No payroll in this period is in the right status for this action.");

            foreach (var p in payrolls)
            {
                try
                {
                    await op(p.PayrollId);
                    result.Succeeded++;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    result.Errors.Add($"{p.EmployeeCode} {p.EmployeeName}: {ex.Message}");
                }
            }
            return result;
        }

        public async Task<bool> CanTransitionStatusAsync(int payrollId, string targetStatus)
        {
            var payroll = await _payrollRepository.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
                return false;

            var validTransitions = new Dictionary<string, string[]>
            {
                { PayrollStatuses.Draft, new[] { PayrollStatuses.PendingReview } },
                { PayrollStatuses.Rejected, new[] { PayrollStatuses.PendingReview } },
                { PayrollStatuses.PendingReview, new[] { PayrollStatuses.PendingApproval, PayrollStatuses.Rejected } },
                { PayrollStatuses.PendingApproval, new[] { PayrollStatuses.Approved, PayrollStatuses.Rejected } },
                { PayrollStatuses.Approved, new[] { PayrollStatuses.PartiallyPaid, PayrollStatuses.Paid } },
                { PayrollStatuses.PartiallyPaid, new[] { PayrollStatuses.Paid, PayrollStatuses.Approved } },
                { PayrollStatuses.Paid, new[] { PayrollStatuses.PartiallyPaid, PayrollStatuses.Approved } }
            };

            return validTransitions.ContainsKey(payroll.Status) && validTransitions[payroll.Status].Contains(targetStatus);
        }

        public async Task<IEnumerable<PayrollException>> GetPayrollExceptionsAsync(int periodId)
        {
            var list = (await _payrollRepository.GetPayrollExceptionsAsync(periodId)).ToList();
            var problems = await _postingService.ValidateMappingsAsync(
                PostingKeys.PayrollSalaryExpense, PostingKeys.PayrollSalaryPayable, PostingKeys.PayrollDeductionPayable,
                PostingKeys.PayrollEmployeeLoan, PostingKeys.PayrollPaymentAccount);
            list.InsertRange(0, problems.Select(p => new PayrollException
            {
                Severity = "Error",
                Code = "POSTING_SETUP",
                EmployeeName = "(Accounting)",
                Message = p + " - approval / payment is blocked until Account > Posting Setup is corrected."
            }));
            return list;
        }

        #endregion

        #region Accounting Integration

        /// <summary>
        /// Accrual journal posted when a payroll is approved:
        ///   Dr  Salary expense (component head when it has exactly one account, else PAYROLL_SALARY_EXPENSE) = gross
        ///       (unpaid leave / absence reduce the expense instead of creating a liability)
        ///   Cr  Employee loans (PAYROLL_EMPLOYEE_LOAN)                                                       = loan installments
        ///   Cr  Deduction liabilities (component head, default PAYROLL_DEDUCTION_PAYABLE)                    = other deductions
        ///   Cr  Salary payable (PAYROLL_SALARY_PAYABLE)                                                      = net salary
        /// </summary>
        private async Task<JournalPostingRequest> BuildPayrollAccrualJournalAsync(Payroll payroll, List<PayrollDetail> details,
            PayrollPeriod period, Guid userId)
        {
            var components = (await _payrollRepository.GetAllSalaryComponentsAsync()).ToDictionary(c => c.ComponentId);
            var headAccountCache = new Dictionary<int, int?>();

            async Task<int?> AccountForComponent(int componentId)
            {
                SalaryComponent c;
                if (!components.TryGetValue(componentId, out c) || !c.AccountHeadId.HasValue)
                    return null;
                int? cached;
                if (!headAccountCache.TryGetValue(c.AccountHeadId.Value, out cached))
                {
                    cached = await _postingService.GetAccountForHeadAsync(c.AccountHeadId.Value);
                    headAccountCache[c.AccountHeadId.Value] = cached;
                }
                return cached;
            }

            var salaryExpense = await _postingService.ResolveAccountAsync(PostingKeys.PayrollSalaryExpense);
            var salaryPayable = await _postingService.ResolveAccountAsync(PostingKeys.PayrollSalaryPayable);

            var lines = new List<JournalLine>();

            foreach (var d in details.Where(d => d.ComponentType == "Earning" && d.Amount != 0))
            {
                var account = await AccountForComponent(d.ComponentId) ?? salaryExpense;
                lines.Add(new JournalLine(account, d.Amount, 0));
            }

            foreach (var d in details.Where(d => d.ComponentType == "Deduction" && d.Amount != 0))
            {
                int account;
                var name = components.ContainsKey(d.ComponentId) ? components[d.ComponentId].Name : "";
                if ((d.Reference ?? "").StartsWith("Loan-"))
                    account = await _postingService.ResolveAccountAsync(PostingKeys.PayrollEmployeeLoan);
                else if (name == UnpaidLeaveComponent || name == AbsenceComponent)
                {
                    // Unpaid leave / absence reduce the expense instead of creating a liability
                    account = await AccountForComponent(d.ComponentId) ?? salaryExpense;
                    lines.Add(new JournalLine(account, -d.Amount, 0));
                    continue;
                }
                else
                    account = await AccountForComponent(d.ComponentId)
                              ?? await _postingService.ResolveAccountAsync(PostingKeys.PayrollDeductionPayable);

                lines.Add(new JournalLine(account, 0, d.Amount));
            }

            lines.Add(new JournalLine(salaryPayable, 0, payroll.NetSalary));

            // Net the debit lines per account (unpaid leave was added as a negative debit)
            var merged = lines.GroupBy(l => new { l.AccountID, Side = l.Credit > 0 ? "C" : "D" })
                              .Select(g => new JournalLine(g.Key.AccountID, g.Sum(x => x.Debit), g.Sum(x => x.Credit)))
                              .Where(l => l.Debit != 0 || l.Credit != 0)
                              .Select(l => l.Debit < 0 ? new JournalLine(l.AccountID, 0, -l.Debit) : l)
                              .ToList();

            var org = await _postingService.GetDefaultOrganizationProjectAsync();

            return new JournalPostingRequest
            {
                OrganizationID = org.OrganizationId,
                ProjectID = org.ProjectId,
                TransactionDate = period.EndDate,
                ReferenceNumber = $"PAY-{period.PeriodId}-{payroll.EmployeeId}",
                Description = $"Payroll {period.Name} - {payroll.EmployeeCode} {payroll.EmployeeName}",
                CreatedBy = userId,
                Lines = merged
            };
        }

        /// <summary>Cash / bank account a payment is made from: the chosen account (must be an active Asset) or the posting setup.</summary>
        private async Task<int> ResolvePaymentAccountAsync(int? accountId)
        {
            if (!accountId.HasValue || accountId.Value <= 0)
                return await _postingService.ResolveAccountAsync(PostingKeys.PayrollPaymentAccount);
            var problem = await _postingService.ValidateAccountForKeyAsync(PostingKeys.PayrollPaymentAccount, accountId.Value);
            if (problem != null)
                throw new InvalidOperationException(problem);
            return accountId.Value;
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
            var rows = await _payrollRepository.GetPaymentStatusRowsAsync(new PayrollStatusFilter { EmployeeId = employeeId });
            var list = new List<Payroll>();
            foreach (var r in rows)
            {
                var p = await _payrollRepository.GetPayrollByIdAsync(r.PayrollId);
                if (p != null) { p.PeriodName = r.PeriodName; list.Add(p); }
            }
            return list;
        }

        public async Task<IEnumerable<PayrollDetail>> GetPayrollDetailsAsync(int payrollId)
        {
            return await _payrollRepository.GetPayrollDetailsByPayrollIdAsync(payrollId);
        }

        public async Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetPayrollSummaryByPeriodAsync(periodId);
        }

        public Task<IEnumerable<PayrollPaymentStatusRow>> GetPaymentStatusAsync(PayrollStatusFilter filter)
        {
            return _payrollRepository.GetPaymentStatusRowsAsync(filter);
        }

        #endregion

        #region Employee Loans

        public async Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansAsync(int employeeId)
        {
            return await _payrollRepository.GetLoansAsync(employeeId > 0 ? employeeId : (int?)null, null);
        }

        public Task<IEnumerable<EmployeeLoan>> GetLoansAsync(int? employeeId, string status)
        {
            return _payrollRepository.GetLoansAsync(employeeId, status);
        }

        public async Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id)
        {
            return await _payrollRepository.GetLoanAsync(id);
        }

        public Task<IEnumerable<LoanTransaction>> GetLoanTransactionsAsync(int loanId)
        {
            return _payrollRepository.GetLoanTransactionsAsync(loanId);
        }

        /// <summary>Expected installments for the remaining balance (one per month from the next due month).</summary>
        public async Task<List<LoanScheduleRow>> GetLoanScheduleAsync(int loanId)
        {
            var loan = await _payrollRepository.GetLoanAsync(loanId);
            var rows = new List<LoanScheduleRow>();
            if (loan == null || loan.MonthlyInstallment <= 0 || loan.RemainingBalance <= 0) return rows;
            if (loan.Status != LoanStatuses.Active && loan.Status != LoanStatuses.Pending) return rows;

            var tx = (await _payrollRepository.GetLoanTransactionsAsync(loanId)).Where(t => t.TransactionType == "Installment").ToList();
            var start = new DateTime(loan.StartDate.Year, loan.StartDate.Month, 1);
            var next = tx.Any() ? new DateTime(tx.Max(t => t.TransactionDate).Year, tx.Max(t => t.TransactionDate).Month, 1).AddMonths(1) : start;
            if (next < start) next = start;

            var balance = loan.RemainingBalance;
            var n = 0;
            while (balance > 0 && n < 600)
            {
                var inst = Math.Min(loan.MonthlyInstallment, balance);
                balance -= inst;
                rows.Add(new LoanScheduleRow { InstallmentNo = tx.Count + (++n), DueMonth = next.AddMonths(n - 1), Installment = inst, BalanceAfter = balance });
            }
            return rows;
        }

        private static void ValidateLoan(EmployeeLoan entity)
        {
            if (entity.EmployeeId <= 0)
                throw new InvalidOperationException("Select an employee.");
            if (entity.PrincipalAmount <= 0)
                throw new InvalidOperationException("Loan amount must be greater than zero.");
            if (entity.MonthlyInstallment <= 0)
                throw new InvalidOperationException("Monthly installment must be greater than zero.");
            if (entity.MonthlyInstallment > entity.PrincipalAmount)
                throw new InvalidOperationException("Monthly installment cannot exceed principal amount.");
            if (entity.StartDate == default(DateTime))
                throw new InvalidOperationException("Start (first deduction) date is required.");
            if (entity.EndDate.HasValue && entity.EndDate.Value.Date < entity.StartDate.Date)
                throw new InvalidOperationException("End date can not be before the start date.");
            if (entity.InterestRate.HasValue && (entity.InterestRate < 0 || entity.InterestRate > 100))
                throw new InvalidOperationException("Interest rate must be between 0 and 100.");
        }

        /// <summary>Records a loan / advance request. It is deducted from payroll only after approval.</summary>
        public async Task<int> CreateEmployeeLoanAsync(EmployeeLoan entity)
        {
            ValidateLoan(entity);
            var employee = await _hrRepository.GetEmployeeByIdAsync(entity.EmployeeId);
            if (employee == null || !employee.IsActive)
                throw new InvalidOperationException("Loans can only be given to active employees.");

            entity.RemainingBalance = entity.PrincipalAmount;
            entity.Status = LoanStatuses.Pending;
            entity.ApprovedBy = null;
            entity.ApprovedOn = null;
            entity.CreatedDate = DateTime.Now;
            if (string.IsNullOrWhiteSpace(entity.Type)) entity.Type = "Loan";

            var id = await _payrollRepository.AddEmployeeLoanAsync(entity);
            await _audit.LogAsync(AuditModules.Payroll, "LoanCreated", "EmployeeLoan", id,
                $"{entity.Type} of {entity.PrincipalAmount:N2} requested for {employee.FirstName} {employee.LastName} (installment {entity.MonthlyInstallment:N2})", null, entity);
            return id;
        }

        /// <summary>
        /// Pending loans can be changed freely. For an approved loan only the installment and end date can change;
        /// principal and balance move only through disbursement and payroll installments.
        /// </summary>
        public async Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity)
        {
            var existing = await _payrollRepository.GetEmployeeLoanByIdAsync(entity.LoanId);
            if (existing == null)
                throw new ArgumentException($"Loan not found: {entity.LoanId}");

            if (existing.Status == LoanStatuses.Pending)
            {
                ValidateLoan(entity);
                entity.RemainingBalance = entity.PrincipalAmount;
                entity.Status = LoanStatuses.Pending;
                entity.ApprovedBy = null;
                entity.ApprovedOn = null;
            }
            else if (existing.Status == LoanStatuses.Active)
            {
                if (entity.MonthlyInstallment <= 0)
                    throw new InvalidOperationException("Monthly installment must be greater than zero.");
                if (entity.PrincipalAmount != existing.PrincipalAmount)
                    throw new InvalidOperationException("The amount of an approved loan can not be changed. Close it and create a new loan.");
                var installment = entity.MonthlyInstallment;
                var endDate = entity.EndDate;
                entity = existing;
                entity.MonthlyInstallment = installment;
                entity.EndDate = endDate;
            }
            else
                throw new InvalidOperationException($"A {existing.Status.ToLowerInvariant()} loan can not be changed.");

            entity.UpdatedDate = DateTime.Now;
            var ok = await _payrollRepository.UpdateEmployeeLoanAsync(entity);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "LoanUpdated", "EmployeeLoan", entity.LoanId, "Loan updated", existing, entity);
            return ok;
        }

        public async Task<bool> DeleteEmployeeLoanAsync(int id)
        {
            var loan = await _payrollRepository.GetEmployeeLoanByIdAsync(id);
            if (loan == null)
                return false;

            if (loan.Status != LoanStatuses.Pending && loan.Status != LoanStatuses.Rejected)
                throw new InvalidOperationException("Only pending or rejected loans can be deleted. Approved loans keep their history.");
            if (await _payrollRepository.HasPostedInstallmentAsync(id))
                throw new InvalidOperationException("Cannot delete a loan that has installments.");

            var ok = await _payrollRepository.DeleteEmployeeLoanAsync(id);
            if (ok)
                await _audit.LogAsync(AuditModules.Payroll, "LoanDeleted", "EmployeeLoan", id, "Loan deleted", loan, null);
            return ok;
        }

        /// <summary>
        /// Approves a pending loan. With <paramref name="disburse"/> the payout is posted at once
        /// (Dr Employee Loan receivable / Cr Cash-Bank) in the same transaction.
        /// </summary>
        public async Task<bool> ApproveLoanAsync(int loanId, Guid approverId, bool disburse, int? paymentAccountId, DateTime? disbursementDate)
        {
            var loan = await _payrollRepository.GetLoanAsync(loanId);
            if (loan == null) throw new InvalidOperationException("Loan not found.");
            if (loan.Status != LoanStatuses.Pending)
                throw new InvalidOperationException($"Loan is '{loan.Status}'. Only a pending loan can be approved.");
            if (loan.CreatedBy.HasValue && loan.CreatedBy == approverId)
                throw new InvalidOperationException("Segregation of duties: you created this loan request and can not approve it.");

            var date = (disbursementDate ?? DateTime.Today).Date;
            JournalPostingRequest journal = null;
            int? cashAccount = null;
            if (disburse)
            {
                var problems = await _postingService.ValidateMappingsAsync(PostingKeys.PayrollEmployeeLoan);
                if (problems.Any())
                    throw new InvalidOperationException("Loan can not be disbursed: " + string.Join("; ", problems));
                var loanAccount = await _postingService.ResolveAccountAsync(PostingKeys.PayrollEmployeeLoan);
                cashAccount = await ResolvePaymentAccountAsync(paymentAccountId);
                var org = await _postingService.GetDefaultOrganizationProjectAsync();
                journal = new JournalPostingRequest
                {
                    OrganizationID = org.OrganizationId,
                    ProjectID = org.ProjectId,
                    TransactionDate = date,
                    ReferenceNumber = $"LOAN-{loanId}",
                    Description = $"{loan.Type} disbursed to {loan.EmployeeCode} {loan.EmployeeName}",
                    CreatedBy = approverId,
                    Lines = new List<JournalLine>
                    {
                        new JournalLine(loanAccount, loan.PrincipalAmount, 0),
                        new JournalLine(cashAccount.Value, 0, loan.PrincipalAmount)
                    }
                };
            }

            var ok = await _payrollRepository.ApproveLoanAsync(loanId, approverId, journal, cashAccount, date);
            await _audit.LogAsync(AuditModules.Payroll, disburse ? "LoanApprovedDisbursed" : "LoanApproved", "EmployeeLoan", loanId,
                $"{loan.Type} {loan.PrincipalAmount:N2} for {loan.EmployeeName} approved" + (disburse ? $" and disbursed ({journal.ReferenceNumber})" : " (disbursement not posted)"),
                new { loan.Status }, new { Status = LoanStatuses.Active, Disbursed = disburse, PaymentAccountID = cashAccount, Date = date });
            return ok;
        }

        public async Task<bool> RejectLoanAsync(int loanId, Guid userId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("Enter the reason for rejecting the loan.");
            var loan = await _payrollRepository.GetLoanAsync(loanId);
            var ok = await _payrollRepository.RejectLoanAsync(loanId, userId, reason);
            if (!ok) throw new InvalidOperationException("Only a pending loan can be rejected.");
            await _audit.LogAsync(AuditModules.Payroll, "LoanRejected", "EmployeeLoan", loanId, $"Loan of {loan?.EmployeeName} rejected: {reason}");
            return true;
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

        public Task<IEnumerable<SalaryPaymentRow>> GetSalaryPaymentRowsAsync(int? payrollId, int? employeeId, int? periodId, DateTime? fromDate, DateTime? toDate, string status = null)
        {
            return _payrollRepository.GetSalaryPaymentRowsAsync(payrollId, employeeId, periodId, fromDate, toDate, status);
        }

        public async Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id)
        {
            return await _payrollRepository.GetSalaryPaymentByIdAsync(id);
        }

        public Task<int> CreateSalaryPaymentAsync(SalaryPayment entity)
        {
            // Payments must go through ProcessSalaryPaymentAsync / PaySalariesAsync so that a journal is posted.
            throw new InvalidOperationException("Salary payments must be recorded with Process Payment so that the accounting entry is posted.");
        }

        /// <summary>Pays one approved payroll in full or in part (Amount 0 = the full remaining amount).</summary>
        public async Task<bool> ProcessSalaryPaymentAsync(int payrollId, SalaryPaymentRequest request)
        {
            await PaySalariesAsync(new[] { new BulkSalaryPaymentItem { PayrollId = payrollId, Amount = request.Amount > 0 ? request.Amount : (decimal?)null } },
                request.PaymentMethod, request.PaymentDate, request.PaymentAccountID, request.PaymentReference, request.CreatedBy, null);
            return true;
        }

        public async Task<BulkActionResult> BulkPaySalariesAsync(BulkSalaryPaymentRequest request, Guid userId)
        {
            if (request == null || request.Items == null || !request.Items.Any())
                throw new InvalidOperationException("Select at least one payroll to pay.");
            var batch = $"BATCH-{DateTime.Now:yyyyMMddHHmmss}";
            var ids = await PaySalariesAsync(request.Items, request.PaymentMethod, request.PaymentDate, request.PaymentAccountID,
                request.PaymentReference, userId, batch);
            return new BulkActionResult { Succeeded = ids.Count, Reference = batch };
        }

        /// <summary>
        /// Records salary payments (all or nothing). Each payment posts Dr Salary Payable / Cr Cash-Bank; the payroll
        /// becomes PartiallyPaid or Paid. Amounts above the remaining salary and duplicate lines are rejected.
        /// </summary>
        private async Task<List<int>> PaySalariesAsync(IEnumerable<BulkSalaryPaymentItem> items, string method, DateTime date,
            int? paymentAccountId, string reference, Guid userId, string batch)
        {
            var list = items.ToList();
            if (list.GroupBy(i => i.PayrollId).Any(g => g.Count() > 1))
                throw new InvalidOperationException("The same payroll was selected more than once.");
            if (date == default(DateTime)) date = DateTime.Today;
            if (date.Date > DateTime.Today.AddDays(1))
                throw new InvalidOperationException("Payment date can not be in the future.");
            method = string.IsNullOrWhiteSpace(method) ? "Bank" : method.Trim();

            var problems = await _postingService.ValidateMappingsAsync(PostingKeys.PayrollSalaryPayable);
            if (problems.Any())
                throw new InvalidOperationException("Salary can not be paid until the posting setup is corrected: " + string.Join("; ", problems));
            var salaryPayable = await _postingService.ResolveAccountAsync(PostingKeys.PayrollSalaryPayable);
            var paymentAccount = await ResolvePaymentAccountAsync(paymentAccountId);
            var org = await _postingService.GetDefaultOrganizationProjectAsync();

            var postings = new List<SalaryPaymentPosting>();
            foreach (var item in list)
            {
                var payroll = await RequirePayrollAsync(item.PayrollId);
                if (payroll.Status != PayrollStatuses.Approved && payroll.Status != PayrollStatuses.PartiallyPaid)
                    throw new InvalidOperationException($"{payroll.EmployeeName}: payroll is '{payroll.StatusLabel}'. Only approved, unpaid payrolls can be paid.");
                var remaining = payroll.NetSalary - payroll.PaidAmount;
                var amount = Math.Round(item.Amount ?? remaining, 2);
                if (amount <= 0)
                    throw new InvalidOperationException($"{payroll.EmployeeName}: payment amount must be greater than zero.");
                if (amount > remaining)
                    throw new InvalidOperationException($"{payroll.EmployeeName}: payment {amount:N2} exceeds the remaining salary {remaining:N2}.");

                var count = (await _payrollRepository.GetSalaryPaymentsByPayrollIdAsync(payroll.PayrollId)).Count();
                var payment = new SalaryPayment
                {
                    PayrollId = payroll.PayrollId,
                    PaymentMethod = method,
                    PaymentDate = date.Date,
                    PaymentReference = reference,
                    Amount = amount,
                    PaymentAccountID = paymentAccount,
                    BatchReference = batch,
                    CreatedBy = userId
                };
                postings.Add(new SalaryPaymentPosting
                {
                    Payment = payment,
                    Journal = new JournalPostingRequest
                    {
                        OrganizationID = org.OrganizationId,
                        ProjectID = org.ProjectId,
                        TransactionDate = payment.PaymentDate,
                        ReferenceNumber = $"SALPAY-{payroll.PayrollId}-{count + 1}",
                        Description = $"Salary payment {payroll.EmployeeCode} {payroll.EmployeeName} ({method} {reference})".Trim(),
                        CreatedBy = userId,
                        Lines = new List<JournalLine>
                        {
                            new JournalLine(salaryPayable, amount, 0),
                            new JournalLine(paymentAccount, 0, amount)
                        }
                    },
                    Audit = new PayrollAuditTrail
                    {
                        Action = amount < remaining ? "PartiallyPaid" : "Paid",
                        PerformedBy = userId,
                        Remarks = $"Paid {amount:N2} via {method}" + (string.IsNullOrWhiteSpace(reference) ? "" : $" ref {reference}")
                    }
                });
            }

            var ids = await _payrollRepository.AddSalaryPaymentsWithJournalAsync(postings);
            for (var i = 0; i < postings.Count; i++)
            {
                var p = postings[i];
                await _audit.LogAsync(AuditModules.Payroll, "SalaryPaid", "SalaryPayment", ids[i],
                    $"Salary payment {p.Payment.Amount:N2} for payroll {p.Payment.PayrollId} ({p.Journal.ReferenceNumber})" + (batch != null ? $", batch {batch}" : ""),
                    null, new { p.Payment.PayrollId, p.Payment.Amount, p.Payment.PaymentMethod, p.Payment.PaymentDate, p.Payment.PaymentReference, p.Payment.PaymentAccountID, Journal = p.Journal.ReferenceNumber });
            }
            return ids;
        }

        /// <summary>Cancels a salary payment and posts the reversal of its journal; the payroll becomes payable again.</summary>
        public async Task<bool> CancelSalaryPaymentAsync(int paymentId, string reason, Guid userId)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("Enter the reason for cancelling the payment.");
            var payment = await _payrollRepository.CancelSalaryPaymentAsync(paymentId, reason.Trim(), userId, DateTime.Today);
            await _audit.LogAsync(AuditModules.Payroll, "SalaryPaymentCancelled", "SalaryPayment", paymentId,
                $"Salary payment {payment.Amount:N2} for payroll {payment.PayrollId} cancelled and reversed: {reason}",
                new { Status = "Paid", payment.Amount, payment.TransactionId }, new { Status = "Cancelled", Reason = reason });
            return true;
        }

        public async Task<bool> UpdateSalaryPaymentStatusAsync(int paymentId, string status)
        {
            if (status == "Cancelled")
                throw new InvalidOperationException("Use Cancel Payment so that the accounting entry is reversed.");
            throw new InvalidOperationException("Payment status is maintained by the payment process and can not be edited directly.");
        }

        #endregion

        #region Reports

        public Task<IEnumerable<PayrollReportRow>> GetPayrollSummaryReportAsync(string groupBy, int? periodId, DateTime? fromDate, DateTime? toDate)
        {
            return _payrollRepository.GetPayrollSummaryReportAsync(groupBy, periodId, fromDate, toDate);
        }

        public Task<IEnumerable<PayrollReportRow>> GetDeductionReportAsync(int? periodId, DateTime? fromDate, DateTime? toDate)
        {
            return _payrollRepository.GetDeductionReportAsync(periodId, fromDate, toDate);
        }

        public Task<IEnumerable<PayrollReportRow>> GetMonthlyPaymentSummaryAsync(DateTime? fromDate, DateTime? toDate, int? employeeId)
        {
            return _payrollRepository.GetMonthlyPaymentSummaryAsync(fromDate, toDate, employeeId);
        }

        /// <summary>Ledger of the account configured for a payroll posting key (salary expense, salary payable, payment account).</summary>
        public async Task<(AccountMapping Mapping, IEnumerable<SalaryLedgerRow> Rows)> GetSalaryLedgerAsync(string mappingKey, DateTime? fromDate, DateTime? toDate)
        {
            var mapping = (await _postingService.GetMappingsAsync()).FirstOrDefault(m => m.MappingKey == mappingKey);
            if (mapping == null || !mapping.AccountID.HasValue)
                return (mapping, Enumerable.Empty<SalaryLedgerRow>());
            return (mapping, await _payrollRepository.GetAccountLedgerAsync(mapping.AccountID.Value, fromDate, toDate));
        }

        public Task<IEnumerable<SalaryLedgerRow>> GetSalaryJournalsAsync(DateTime? fromDate, DateTime? toDate)
        {
            return _payrollRepository.GetSalaryJournalsAsync(fromDate, toDate);
        }

        public Task<byte[]> GeneratePayslipAsync(int payrollId)
        {
            return Task.FromResult(new byte[0]);
        }

        public Task<byte[]> GenerateSalarySheetAsync(int periodId)
        {
            return Task.FromResult(new byte[0]);
        }

        public Task<byte[]> GenerateDepartmentSummaryAsync(int periodId)
        {
            return Task.FromResult(new byte[0]);
        }

        public Task<byte[]> GenerateTaxReportAsync(int periodId)
        {
            return Task.FromResult(new byte[0]);
        }

        public Task<byte[]> GenerateBankTransferFileAsync(int periodId)
        {
            return Task.FromResult(new byte[0]);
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
            var id = await _payrollRepository.AddOvertimeEntryAsync(entity);
            await _audit.LogAsync(AuditModules.Payroll, "OvertimeAdded", "OvertimeEntry", id, $"Overtime {entity.OvertimeHours}h for employee {entity.EmployeeId}", null, entity);
            return id;
        }

        public async Task<bool> UpdateOvertimeEntryAsync(OvertimeEntry entity)
        {
            if (entity.OvertimeHours <= 0)
                throw new InvalidOperationException("Overtime hours must be greater than zero.");

            if (entity.OvertimeRate <= 0)
                throw new InvalidOperationException("Overtime rate must be greater than zero.");

            entity.Amount = entity.OvertimeHours * entity.OvertimeRate;
            var ok = await _payrollRepository.UpdateOvertimeEntryAsync(entity);
            if (ok) await _audit.LogAsync(AuditModules.Payroll, "OvertimeUpdated", "OvertimeEntry", entity.OvertimeId, "Overtime updated", null, entity);
            return ok;
        }

        public async Task<bool> DeleteOvertimeEntryAsync(int id)
        {
            var ok = await _payrollRepository.DeleteOvertimeEntryAsync(id);
            if (ok) await _audit.LogAsync(AuditModules.Payroll, "OvertimeDeleted", "OvertimeEntry", id, "Overtime deleted");
            return ok;
        }

        public async Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetOvertimeEntriesByPeriodAsync(periodId);
        }

        public async Task<int> AddBonusEntryAsync(BonusEntry entity)
        {
            if (entity.Amount <= 0)
                throw new InvalidOperationException("Bonus amount must be greater than zero.");

            var id = await _payrollRepository.AddBonusEntryAsync(entity);
            await _audit.LogAsync(AuditModules.Payroll, "BonusAdded", "BonusEntry", id, $"Bonus {entity.Amount:N2} for employee {entity.EmployeeId}", null, entity);
            return id;
        }

        public async Task<bool> UpdateBonusEntryAsync(BonusEntry entity)
        {
            if (entity.Amount <= 0)
                throw new InvalidOperationException("Bonus amount must be greater than zero.");

            var ok = await _payrollRepository.UpdateBonusEntryAsync(entity);
            if (ok) await _audit.LogAsync(AuditModules.Payroll, "BonusUpdated", "BonusEntry", entity.BonusId, "Bonus updated", null, entity);
            return ok;
        }

        public async Task<bool> DeleteBonusEntryAsync(int id)
        {
            var ok = await _payrollRepository.DeleteBonusEntryAsync(id);
            if (ok) await _audit.LogAsync(AuditModules.Payroll, "BonusDeleted", "BonusEntry", id, "Bonus deleted");
            return ok;
        }

        public async Task<IEnumerable<BonusEntry>> GetBonusEntriesByPeriodAsync(int periodId)
        {
            return await _payrollRepository.GetBonusEntriesByPeriodAsync(periodId);
        }

        #endregion
    }
}
