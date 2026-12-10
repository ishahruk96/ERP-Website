using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Common.ViewModels;
using ERP.Service.Interfaces;
using ERP.Web.Filters;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Payroll and salary payment cycle. Every action is authorised on the server by role
    /// (see ErpRoles); segregation of duties (preparer / reviewer / approver) is enforced in PayrollService.
    /// </summary>
    [CustomAuthorize(ErpRoles.SalaryView)]
    public class PayrollController : BaseController
    {
        private readonly IPayrollService _payrollService;
        private readonly IHRService _hrService;
        private readonly IPostingService _postingService;

        public PayrollController(IPayrollService payrollService, IHRService hrService, IPostingService postingService, ILog logger)
        {
            _payrollService = payrollService;
            _hrService = hrService;
            _postingService = postingService;
            _logger = logger;
        }

        private JsonResult Ok(string message, object extra = null)
        {
            return Json(new { Success = true, success = true, Message = message, message, Data = extra });
        }

        private JsonResult Fail(Exception ex, string logMessage)
        {
            if (!(ex is InvalidOperationException) && !(ex is ArgumentException))
                _logger.Error(logMessage, ex);
            return Json(new { Success = false, success = false, Message = ERP.Web.Filters.SafeError.Message(ex), message = ERP.Web.Filters.SafeError.Message(ex) });
        }

        private static DateTime? ParseDate(string value)
        {
            DateTime d;
            return DateTime.TryParse(value, out d) ? d : (DateTime?)null;
        }

        #region Dashboard

        public async Task<ActionResult> Index()
        {
            var periods = (await _payrollService.GetAllPayrollPeriodsAsync()).ToList();
            // Current period = the latest period that has started; previously the newest period was used even
            // when it lay in the future (and was empty). If none has started yet, the earliest upcoming one.
            var currentPeriod = periods.Where(p => p.StartDate.Date <= DateTime.Today).OrderByDescending(p => p.StartDate).ThenByDescending(p => p.PeriodId).FirstOrDefault()
                                ?? periods.OrderBy(p => p.StartDate).FirstOrDefault();

            if (currentPeriod != null)
            {
                var summary = await _payrollService.GetPayrollSummaryByPeriodAsync(currentPeriod.PeriodId);
                ViewBag.Summary = summary;
                ViewBag.CurrentPeriod = currentPeriod;
            }

            return View(periods);
        }

        #endregion

        #region Payroll Periods

        public async Task<ActionResult> Periods()
        {
            var periods = await _payrollService.GetAllPayrollPeriodsAsync();
            return View(periods);
        }

        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public ActionResult CreatePeriod()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> CreatePeriod(PayrollPeriod model)
        {
            try
            {
                ModelState.Remove("Name");   // derived from the dates
                if (ModelState.IsValid)
                {
                    model.CreatedBy = GetCurrentUserId();
                    await _payrollService.CreatePayrollPeriodAsync(model);
                    TempData["SuccessMessage"] = $"Payroll period '{model.Name}' created.";
                    return RedirectToAction(nameof(Periods));
                }
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Warn("Error creating payroll period: " + ex.Message);
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return View(model);
            }
        }

        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> EditPeriod(int id)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(id);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }
            return View(period);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> EditPeriod(PayrollPeriod model)
        {
            try
            {
                ModelState.Remove("Name");
                if (ModelState.IsValid)
                {
                    model.UpdatedBy = GetCurrentUserId();
                    await _payrollService.UpdatePayrollPeriodAsync(model);
                    TempData["SuccessMessage"] = $"Payroll period '{model.Name}' updated.";
                    return RedirectToAction(nameof(Periods));
                }
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Error updating payroll period {model.PeriodId}: {ex.Message}");
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return View(model);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<JsonResult> DeletePeriod(int id)
        {
            try
            {
                var result = await _payrollService.DeletePayrollPeriodAsync(id);
                return Json(new { Success = result, Message = result ? "Period deleted successfully." : "Period not found." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error deleting period {id}");
            }
        }

        #endregion

        #region Salary Components

        public async Task<ActionResult> Components()
        {
            var components = await _payrollService.GetAllSalaryComponentsAsync();
            return View(components);
        }

        /// <summary>Account heads for the salary-component form (payroll setup roles may not open the Account module).</summary>
        [HttpGet]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<JsonResult> GetAccountHeads()
        {
            var accountService = (IAccountService)DependencyResolver.Current.GetService(typeof(IAccountService));
            var data = await accountService.GetAllAccountHeadAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public ActionResult CreateComponent()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> CreateComponent(SalaryComponent model)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    model.CreatedBy = GetCurrentUserId();
                    await _payrollService.CreateSalaryComponentAsync(model);
                    TempData["SuccessMessage"] = "Salary component created successfully.";
                    return RedirectToAction(nameof(Components));
                }
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Warn("Error creating salary component: " + ex.Message);
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return View(model);
            }
        }

        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> EditComponent(int id)
        {
            var component = await _payrollService.GetSalaryComponentByIdAsync(id);
            if (component == null)
            {
                TempData["ErrorMessage"] = "Component not found.";
                return RedirectToAction(nameof(Components));
            }
            return View(component);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<ActionResult> EditComponent(SalaryComponent model)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    model.UpdatedBy = GetCurrentUserId();
                    await _payrollService.UpdateSalaryComponentAsync(model);
                    TempData["SuccessMessage"] = "Salary component updated successfully.";
                    return RedirectToAction(nameof(Components));
                }
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Error updating salary component {model.ComponentId}: {ex.Message}");
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return View(model);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollSetup)]
        public async Task<JsonResult> DeleteComponent(int id)
        {
            try
            {
                var result = await _payrollService.DeleteSalaryComponentAsync(id);
                return Json(new { Success = result, Message = result ? "Component deleted successfully." : "Component not found." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error deleting component {id}");
            }
        }

        #endregion

        #region Employee Salary Structure

        public async Task<ActionResult> EmployeeSalaryStructure(int employeeId)
        {
            var viewModel = await _payrollService.GetEmployeeSalaryStructureViewAsync(employeeId);
            ViewBag.History = await _payrollService.GetSalaryStructureHistoryAsync(employeeId);
            return View(viewModel);
        }

        [CustomAuthorize(ErpRoles.SalaryManage)]
        public async Task<ActionResult> AssignSalaryStructure(int employeeId)
        {
            ViewBag.EmployeeId = employeeId;
            ViewBag.Components = await _payrollService.GetAllSalaryComponentsAsync();
            try
            {
                var current = await _payrollService.GetEmployeeSalaryStructureViewAsync(employeeId);
                ViewBag.Current = current.Components.ToDictionary(c => c.ComponentId, c => c.Amount);
                ViewBag.EmployeeName = current.EmployeeName;
            }
            catch (ArgumentException)
            {
                TempData["ErrorMessage"] = "Employee not found.";
                return RedirectToAction("EmployeeList", "HR");
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.SalaryManage)]
        public async Task<ActionResult> AssignSalaryStructure(EmployeeSalaryStructureRequest request)
        {
            try
            {
                await _payrollService.AssignSalaryStructureAsync(request);
                TempData["SuccessMessage"] = "Salary structure assigned successfully.";
                return RedirectToAction("EmployeeSalaryStructure", new { employeeId = request.EmployeeId });
            }
            catch (Exception ex)
            {
                _logger.Warn($"Error assigning salary structure for employee {request?.EmployeeId}: {ex.Message}");
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return RedirectToAction("AssignSalaryStructure", new { employeeId = request?.EmployeeId });
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalaryManage)]
        public async Task<JsonResult> DeleteSalaryStructure(int id)
        {
            try
            {
                var result = await _payrollService.DeleteSalaryStructureAsync(id);
                return Json(new { Success = result, Message = result ? "Structure deleted successfully." : "Structure not found." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error deleting salary structure {id}");
            }
        }

        #endregion

        #region Payroll Generation

        [CustomAuthorize(ErpRoles.PayrollPrepare)]
        public async Task<ActionResult> Generate(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Period = period;
            var employees = await _hrService.GetActiveEmployeesAsync();
            ViewBag.Employees = employees;

            return View();
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollPrepare)]
        public async Task<JsonResult> GeneratePayroll(int periodId, List<int> employeeIds)
        {
            try
            {
                var result = await _payrollService.GeneratePayrollAsync(periodId, employeeIds, GetCurrentUserId());
                return Json(new
                {
                    Success = result.Success,
                    Message = result.Message,
                    GeneratedCount = result.GeneratedCount,
                    FailedCount = result.FailedCount,
                    Errors = result.Errors
                });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error generating payroll for period {periodId}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollPrepare)]
        public async Task<JsonResult> RegeneratePayroll(int periodId)
        {
            try
            {
                var result = await _payrollService.RegeneratePayrollAsync(periodId, GetCurrentUserId());
                return Json(new { Success = result, Message = result ? "Unposted payrolls regenerated as Draft. Approved / paid payrolls were kept." : "Failed to regenerate payroll." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error regenerating payroll for period {periodId}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollApprove)]
        public async Task<JsonResult> LockPeriod(int periodId)
        {
            try
            {
                var result = await _payrollService.LockPayrollPeriodAsync(periodId);
                return Json(new { Success = result, Message = result ? "Period locked successfully." : "Failed to lock period." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error locking period {periodId}");
            }
        }

        #endregion

        #region Payroll List / workbench

        public async Task<ActionResult> PayrollList(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Period = period;
            ViewBag.Role = GetCurrentRoleName();
            ViewBag.UserId = GetCurrentUserId();
            var payrolls = await _payrollService.GetPayrollsByPeriodIdAsync(periodId);
            var exceptions = (await _payrollService.GetPayrollExceptionsAsync(periodId)).ToList();
            ViewBag.ErrorCount = exceptions.Count(e => e.Severity == "Error");
            ViewBag.WarningCount = exceptions.Count(e => e.Severity == "Warning");
            ViewBag.PaymentAccounts = await _postingService.GetAccountsForKeyAsync(PostingKeys.PayrollPaymentAccount);
            return View(payrolls);
        }

        /// <summary>Exception report: problems to fix before the period's payroll is approved.</summary>
        public async Task<ActionResult> Exceptions(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }
            ViewBag.Period = period;
            var list = await _payrollService.GetPayrollExceptionsAsync(periodId);
            return View(list.OrderBy(e => e.Severity == "Error" ? 0 : 1).ThenBy(e => e.EmployeeName).ToList());
        }

        public async Task<ActionResult> PayrollDetails(int id)
        {
            var payroll = await _payrollService.GetPayrollByIdAsync(id);
            if (payroll == null)
            {
                TempData["ErrorMessage"] = "Payroll not found.";
                return RedirectToAction(nameof(Periods));
            }

            var period = await _payrollService.GetPayrollPeriodByIdAsync(payroll.PeriodId);
            payroll.PeriodName = period?.Name;
            payroll.PeriodStart = period?.StartDate;
            payroll.PeriodEnd = period?.EndDate;

            ViewBag.Details = await _payrollService.GetPayrollDetailsAsync(id);
            ViewBag.AuditTrails = await _payrollService.GetAuditTrailsAsync(id);
            ViewBag.Payments = await _payrollService.GetSalaryPaymentRowsAsync(id, null, null, null, null);
            ViewBag.Role = GetCurrentRoleName();
            return View(payroll);
        }

        #endregion

        #region Payroll Workflow

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollPrepare)]
        public async Task<JsonResult> SubmitPayroll(int payrollId)
        {
            try
            {
                await _payrollService.SubmitPayrollAsync(payrollId, GetCurrentUserId());
                return Ok("Payroll submitted for review.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error submitting payroll {payrollId}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollReview)]
        public async Task<JsonResult> ReviewPayroll(int payrollId)
        {
            try
            {
                await _payrollService.ReviewPayrollAsync(payrollId, GetCurrentUserId());
                return Ok("Payroll reviewed and sent for approval.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error reviewing payroll {payrollId}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollApprove)]
        public async Task<JsonResult> ApprovePayroll(int payrollId)
        {
            try
            {
                await _payrollService.ApprovePayrollAsync(payrollId, GetCurrentUserId());
                return Ok("Payroll approved and posted to accounting.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error approving payroll {payrollId}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollReject)]
        public async Task<JsonResult> RejectPayroll(int payrollId, string remarks)
        {
            try
            {
                await _payrollService.RejectPayrollAsync(payrollId, GetCurrentUserId(), remarks);
                return Ok("Payroll rejected.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error rejecting payroll {payrollId}");
            }
        }

        /// <summary>Submit / review / approve / reject all payrolls of a period that are in the matching status.</summary>
        [HttpPost]
        public async Task<JsonResult> BulkWorkflow(int periodId, string op, string remarks)
        {
            var role = GetCurrentRoleName();
            string group;
            switch ((op ?? "").ToLowerInvariant())
            {
                case "submit": group = ErpRoles.PayrollPrepare; break;
                case "review": group = ErpRoles.PayrollReview; break;
                case "approve": group = ErpRoles.PayrollApprove; break;
                case "reject": group = ErpRoles.PayrollReject; break;
                default: return Json(new { Success = false, Message = "Unknown action." });
            }
            if (!ErpRoles.IsInGroup(role, group))
                return Json(new { Success = false, Message = $"Access denied: the {role} role can not {op} payroll." });

            try
            {
                var result = await _payrollService.BulkWorkflowAsync(periodId, op, GetCurrentUserId(), remarks);
                return Json(new
                {
                    Success = result.Succeeded > 0,
                    Message = $"{result.Succeeded} payroll(s) processed" + (result.Failed > 0 ? $", {result.Failed} failed." : "."),
                    result.Errors
                });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error in bulk {op} for period {periodId}");
            }
        }

        #endregion

        #region Employee Loans

        /// <summary>Loans of one employee, or of all employees when employeeId is 0 (menu link).</summary>
        public async Task<ActionResult> EmployeeLoans(int employeeId = 0, string status = null)
        {
            var loans = await _payrollService.GetLoansAsync(employeeId > 0 ? employeeId : (int?)null, status);
            ViewBag.EmployeeId = employeeId;
            ViewBag.Status = status;
            ViewBag.Role = GetCurrentRoleName();
            ViewBag.PaymentAccounts = await _postingService.GetAccountsForKeyAsync(PostingKeys.PayrollPaymentAccount);
            return View(loans);
        }

        public async Task<ActionResult> LoanDetails(int id)
        {
            var loan = await _payrollService.GetEmployeeLoanByIdAsync(id);
            if (loan == null)
            {
                TempData["ErrorMessage"] = "Loan not found.";
                return RedirectToAction(nameof(EmployeeLoans));
            }
            ViewBag.Transactions = await _payrollService.GetLoanTransactionsAsync(id);
            ViewBag.Schedule = await _payrollService.GetLoanScheduleAsync(id);
            return View(loan);
        }

        [CustomAuthorize(ErpRoles.LoanManage)]
        public async Task<ActionResult> CreateLoan(int employeeId = 0)
        {
            ViewBag.EmployeeId = employeeId;
            ViewBag.Employees = await _hrService.GetActiveEmployeesAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.LoanManage)]
        public async Task<ActionResult> CreateLoan(EmployeeLoan model)
        {
            try
            {
                ModelState.Remove("Status");
                ModelState.Remove("RemainingBalance");
                if (ModelState.IsValid)
                {
                    model.CreatedBy = GetCurrentUserId();
                    await _payrollService.CreateEmployeeLoanAsync(model);
                    TempData["SuccessMessage"] = "Loan request recorded. It will be deducted from payroll after approval.";
                    return RedirectToAction("EmployeeLoans", new { employeeId = 0 });
                }
            }
            catch (Exception ex)
            {
                _logger.Warn("Error creating employee loan: " + ex.Message);
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
            }
            ViewBag.EmployeeId = model.EmployeeId;
            ViewBag.Employees = await _hrService.GetActiveEmployeesAsync();
            return View(model);
        }

        [CustomAuthorize(ErpRoles.LoanManage)]
        public async Task<ActionResult> EditLoan(int id)
        {
            var loan = await _payrollService.GetEmployeeLoanByIdAsync(id);
            if (loan == null)
            {
                TempData["ErrorMessage"] = "Loan not found.";
                return RedirectToAction(nameof(EmployeeLoans));
            }
            return View(loan);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.LoanManage)]
        public async Task<ActionResult> EditLoan(EmployeeLoan model)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    model.UpdatedBy = GetCurrentUserId();
                    await _payrollService.UpdateEmployeeLoanAsync(model);
                    TempData["SuccessMessage"] = "Loan updated successfully.";
                    return RedirectToAction("LoanDetails", new { id = model.LoanId });
                }
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Error updating loan {model.LoanId}: {ex.Message}");
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return View(model);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.LoanManage)]
        public async Task<JsonResult> DeleteLoan(int id)
        {
            try
            {
                var result = await _payrollService.DeleteEmployeeLoanAsync(id);
                return Json(new { Success = result, Message = result ? "Loan deleted successfully." : "Loan not found." });
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error deleting loan {id}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollApprove)]
        public async Task<JsonResult> ApproveLoan(int id, bool disburse, int? paymentAccountId, string disbursementDate)
        {
            try
            {
                await _payrollService.ApproveLoanAsync(id, GetCurrentUserId(), disburse, paymentAccountId, ParseDate(disbursementDate));
                return Ok(disburse ? "Loan approved and disbursement posted." : "Loan approved.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error approving loan {id}");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollApprove)]
        public async Task<JsonResult> RejectLoan(int id, string reason)
        {
            try
            {
                await _payrollService.RejectLoanAsync(id, GetCurrentUserId(), reason);
                return Ok("Loan rejected.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error rejecting loan {id}");
            }
        }

        #endregion

        #region Salary Payments

        /// <summary>Payment history: one payroll, or every payment (menu link, payrollId = 0) with filters.</summary>
        public async Task<ActionResult> SalaryPayments(int payrollId = 0, int? periodId = null, string fromDate = null, string toDate = null, string status = null)
        {
            ViewBag.PayrollId = payrollId;
            ViewBag.PeriodId = periodId;
            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.Status = status;
            ViewBag.Role = GetCurrentRoleName();
            ViewBag.Periods = await _payrollService.GetAllPayrollPeriodsAsync();
            var rows = await _payrollService.GetSalaryPaymentRowsAsync(payrollId > 0 ? payrollId : (int?)null, null, periodId,
                ParseDate(fromDate), ParseDate(toDate), string.IsNullOrWhiteSpace(status) ? null : status);
            return View(rows.ToList());
        }

        /// <summary>Employee-wise payment status (paid / partially paid / unpaid) with filters.</summary>
        public async Task<ActionResult> PaymentStatus(int? periodId = null, int? departmentId = null, string status = null, int? employeeId = null)
        {
            ViewBag.Periods = await _payrollService.GetAllPayrollPeriodsAsync();
            ViewBag.Departments = await _hrService.GetAllDepartmentsAsync();
            ViewBag.PeriodId = periodId;
            ViewBag.DepartmentId = departmentId;
            ViewBag.Status = status;
            var rows = await _payrollService.GetPaymentStatusAsync(new PayrollStatusFilter
            {
                PeriodId = periodId,
                DepartmentId = departmentId,
                EmployeeId = employeeId,
                Status = status
            });
            return View(rows.ToList());
        }

        [CustomAuthorize(ErpRoles.PayrollPay)]
        public async Task<ActionResult> ProcessPayment(int payrollId)
        {
            var payroll = await _payrollService.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
            {
                TempData["ErrorMessage"] = "Payroll not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Payroll = payroll;
            ViewBag.PaymentAccounts = await _postingService.GetAccountsForKeyAsync(PostingKeys.PayrollPaymentAccount);
            ViewBag.PaymentInfo = await _hrService.GetEmployeePaymentInfoForRoleAsync(payroll.EmployeeId, GetCurrentRoleName());
            return View(new SalaryPaymentRequest { PayrollId = payrollId, PaymentDate = DateTime.Today, Amount = payroll.RemainingAmount });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [CustomAuthorize(ErpRoles.PayrollPay)]
        public async Task<ActionResult> ProcessPayment(SalaryPaymentRequest request)
        {
            try
            {
                request.CreatedBy = GetCurrentUserId();
                await _payrollService.ProcessSalaryPaymentAsync(request.PayrollId, request);
                TempData["SuccessMessage"] = $"Salary payment of {request.Amount:N2} recorded and posted.";
                return RedirectToAction("PayrollDetails", new { id = request.PayrollId });
            }
            catch (Exception ex)
            {
                _logger.Warn($"Error processing payment for payroll {request.PayrollId}: {ex.Message}");
                TempData["ErrorMessage"] = ERP.Web.Filters.SafeError.Message(ex);
                return RedirectToAction("ProcessPayment", new { payrollId = request.PayrollId });
            }
        }

        /// <summary>Pays several approved payrolls at once (full remaining amount, or the given amounts).</summary>
        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollPay)]
        public async Task<JsonResult> BulkPay(BulkSalaryPaymentRequest request)
        {
            try
            {
                var result = await _payrollService.BulkPaySalariesAsync(request, GetCurrentUserId());
                return Ok($"{result.Succeeded} salary payment(s) recorded (batch {result.Reference}).", new { result.Reference });
            }
            catch (Exception ex)
            {
                return Fail(ex, "Error in bulk salary payment");
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PayrollPay)]
        public async Task<JsonResult> CancelPayment(int paymentId, string reason)
        {
            try
            {
                await _payrollService.CancelSalaryPaymentAsync(paymentId, reason, GetCurrentUserId());
                return Ok("Payment cancelled and its journal reversed.");
            }
            catch (Exception ex)
            {
                return Fail(ex, $"Error cancelling payment {paymentId}");
            }
        }

        #endregion

        #region Reports

        public async Task<ActionResult> Reports()
        {
            ViewBag.Periods = await _payrollService.GetAllPayrollPeriodsAsync();
            ViewBag.Departments = await _hrService.GetAllDepartmentsAsync();
            return View();
        }

        /// <summary>Data for the payroll / HR / accounting salary reports (rendered client-side).</summary>
        [HttpGet]
        public async Task<JsonResult> GetReport(string report, int? periodId, int? departmentId, string fromDate, string toDate, int? employeeId)
        {
            try
            {
                var from = ParseDate(fromDate);
                var to = ParseDate(toDate);
                object data;
                switch (report)
                {
                    case "summary-department": data = await _payrollService.GetPayrollSummaryReportAsync("Department", periodId, from, to); break;
                    case "summary-period": data = await _payrollService.GetPayrollSummaryReportAsync("Period", periodId, from, to); break;
                    case "summary-status": data = await _payrollService.GetPayrollSummaryReportAsync("Status", periodId, from, to); break;
                    case "deductions": data = await _payrollService.GetDeductionReportAsync(periodId, from, to); break;
                    case "monthly-payments": data = await _payrollService.GetMonthlyPaymentSummaryAsync(from, to, employeeId); break;
                    case "employee-wise":
                    case "pending":
                    case "partially-paid":
                    case "paid":
                    case "unpaid":
                        var status = report == "pending" ? null : report == "partially-paid" ? PayrollStatuses.PartiallyPaid
                                   : report == "paid" ? PayrollStatuses.Paid : report == "unpaid" ? "Unpaid" : null;
                        var rows = await _payrollService.GetPaymentStatusAsync(new PayrollStatusFilter
                        {
                            PeriodId = periodId, DepartmentId = departmentId, EmployeeId = employeeId, FromDate = from, ToDate = to, Status = status
                        });
                        if (report == "pending")
                            rows = rows.Where(r => PayrollStatuses.Unposted.Contains(r.Status));
                        data = rows;
                        break;
                    case "payments": data = await _payrollService.GetSalaryPaymentRowsAsync(null, employeeId, periodId, from, to); break;
                    case "exceptions":
                        if (!periodId.HasValue) return Json(new { success = false, message = "Select a period." }, JsonRequestBehavior.AllowGet);
                        data = await _payrollService.GetPayrollExceptionsAsync(periodId.Value);
                        break;
                    case "ledger-expense":
                    case "ledger-payable":
                    case "ledger-payment":
                        var key = report == "ledger-expense" ? PostingKeys.PayrollSalaryExpense
                                : report == "ledger-payable" ? PostingKeys.PayrollSalaryPayable : PostingKeys.PayrollPaymentAccount;
                        var ledger = await _payrollService.GetSalaryLedgerAsync(key, from, to);
                        if (ledger.Mapping == null || !ledger.Mapping.AccountID.HasValue)
                            return Json(new { success = false, message = "The posting account for this report is not configured (Account > Posting Setup)." }, JsonRequestBehavior.AllowGet);
                        var lj = Json(new { success = true, account = ledger.Mapping.AccountCode + " - " + ledger.Mapping.AccountName, data = ledger.Rows }, JsonRequestBehavior.AllowGet);
                        lj.MaxJsonLength = int.MaxValue;
                        return lj;
                    case "salary-journals": data = await _payrollService.GetSalaryJournalsAsync(from, to); break;
                    default: return Json(new { success = false, message = "Unknown report." }, JsonRequestBehavior.AllowGet);
                }
                var result = Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
                result.MaxJsonLength = int.MaxValue;   // large reports exceeded the 2 MB default
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading payroll report {report}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        public async Task<ActionResult> Payslip(int payrollId)
        {
            var payroll = await _payrollService.GetPayrollByIdAsync(payrollId);
            if (payroll == null)
            {
                TempData["ErrorMessage"] = "Payroll not found.";
                return RedirectToAction(nameof(Periods));
            }

            var period = await _payrollService.GetPayrollPeriodByIdAsync(payroll.PeriodId);
            payroll.PeriodName = period?.Name;
            payroll.PeriodStart = period?.StartDate;
            payroll.PeriodEnd = period?.EndDate;
            ViewBag.Details = await _payrollService.GetPayrollDetailsAsync(payrollId);

            return View(payroll);
        }

        /// <summary>PDF generation is not implemented; the payslip page is printable (browser "Save as PDF").</summary>
        public ActionResult DownloadPayslip(int payrollId)
        {
            return RedirectToAction("Payslip", new { payrollId, print = 1 });
        }

        public async Task<ActionResult> SalarySheet(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Period = period;
            var payrolls = await _payrollService.GetPayrollsByPeriodIdAsync(periodId);
            return View(payrolls);
        }

        public ActionResult DownloadSalarySheet(int periodId)
        {
            return RedirectToAction("SalarySheet", new { periodId, print = 1 });
        }

        public async Task<ActionResult> DepartmentSummary(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Period = period;
            var summary = await _payrollService.GetPayrollSummaryByPeriodAsync(periodId);
            return View(summary);
        }

        public async Task<ActionResult> TaxReport(int periodId)
        {
            var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
            if (period == null)
            {
                TempData["ErrorMessage"] = "Period not found.";
                return RedirectToAction(nameof(Periods));
            }

            ViewBag.Period = period;
            // Taxable lines of every payroll in the period (previously the period id was passed as a payroll id)
            var payrolls = await _payrollService.GetPayrollsByPeriodIdAsync(periodId);
            var lines = new List<PayrollDetail>();
            foreach (var p in payrolls)
                lines.AddRange((await _payrollService.GetPayrollDetailsAsync(p.PayrollId)).Where(d => d.IsTaxable));
            ViewBag.Payrolls = payrolls.ToDictionary(p => p.PayrollId);
            return View(lines);
        }

        #endregion
    }
}
