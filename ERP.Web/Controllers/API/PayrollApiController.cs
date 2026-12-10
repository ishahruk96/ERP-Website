using ERP.Web.Filters;
using ERP.Common.Security;
using ERP.Common.Models;
using ERP.Common.ViewModels;
using ERP.Service.Interfaces;
using ERP.Web.Controllers.Api;
using ERP.Web.Handlers;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Mvc;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/payroll")]
    [JwtAuthenticationWrite(ErpRoles.SalaryView, PayrollApiController.AnyPayrollWriter)]
    public class PayrollApiController : BaseApiController
    {
        /// <summary>Every non read-only role; each write action narrows this with its own role group.</summary>
        public const string AnyPayrollWriter = "SuperAdmin,OrgAdmin,HR,PayrollPreparer,PayrollReviewer,PayrollApprover,Accountant";

        private readonly IPayrollService _payrollService;
         private readonly IHRService _hrService;

        // Parameterless constructor for Web API
        public PayrollApiController()
        {
            _payrollService = Mvc.DependencyResolver.Current.GetService<IPayrollService>();
            _hrService = Mvc.DependencyResolver.Current.GetService<IHRService>();
            _logger = LogManager.GetLogger(typeof(PayrollApiController));
        }

        // Constructor with dependencies
        public PayrollApiController(IPayrollService payrollService,IHRService hrService, ILog logger)
        {
            _payrollService = payrollService;
             _hrService = hrService;
            _logger = logger;
        }


        #region Salary Components

        [Http.HttpGet]
        [Http.Route("components")]
        public async Task<IHttpActionResult> GetSalaryComponents()
        {
            try
            {
                var components = await _payrollService.GetAllSalaryComponentsAsync();
                return SuccessResponse(components, "Salary components retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching salary components", ex);
                return ErrorResponse(ex, "Failed to retrieve salary components");
            }
        }

        [Http.HttpGet]
        [Http.Route("components/{id:int}")]
        public async Task<IHttpActionResult> GetSalaryComponentById(int id)
        {
            try
            {
                var component = await _payrollService.GetSalaryComponentByIdAsync(id);
                if (component == null)
                    return NotFoundResponse("Salary component not found");

                return SuccessResponse(component, "Salary component retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching salary component {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve salary component");
            }
        }

        [Http.HttpGet]
        [Http.Route("components/earnings")]
        public async Task<IHttpActionResult> GetEarningComponents()
        {
            try
            {
                var components = await _payrollService.GetEarningComponentsAsync();
                return SuccessResponse(components, "Earning components retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching earning components", ex);
                return ErrorResponse(ex, "Failed to retrieve earning components");
            }
        }

        [Http.HttpGet]
        [Http.Route("components/deductions")]
        public async Task<IHttpActionResult> GetDeductionComponents()
        {
            try
            {
                var components = await _payrollService.GetDeductionComponentsAsync();
                return SuccessResponse(components, "Deduction components retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching deduction components", ex);
                return ErrorResponse(ex, "Failed to retrieve deduction components");
            }
        }

        [Http.HttpPost]
        [Http.Route("components")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> CreateSalaryComponent([Http.FromBody] SalaryComponent model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                var id = await _payrollService.CreateSalaryComponentAsync(model);
                return SuccessResponse(new { ComponentId = id }, "Salary component created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating salary component", ex);
                return ErrorResponse(ex, "Failed to create salary component");
            }
        }

        [Http.HttpPut]
        [Http.Route("components/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> UpdateSalaryComponent(int id, [Http.FromBody] SalaryComponent model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.ComponentId)
                    return BadRequestResponse("ID mismatch");

                model.UpdatedBy = GetCurrentUserId();
                var result = await _payrollService.UpdateSalaryComponentAsync(model);
                return SuccessResponse(result, "Salary component updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating salary component {id}", ex);
                return ErrorResponse(ex, "Failed to update salary component");
            }
        }

        [Http.HttpDelete]
        [Http.Route("components/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> DeleteSalaryComponent(int id)
        {
            try
            {
                var result = await _payrollService.DeleteSalaryComponentAsync(id);
                return SuccessResponse(new { Deleted = result }, "Salary component deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting salary component {id}", ex);
                return ErrorResponse(ex, "Failed to delete salary component");
            }
        }

        #endregion

        #region Payroll Periods

        [Http.HttpGet]
        [Http.Route("periods")]
        public async Task<IHttpActionResult> GetPayrollPeriods()
        {
            try
            {
                var periods = await _payrollService.GetAllPayrollPeriodsAsync();
                return SuccessResponse(periods, "Payroll periods retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching payroll periods", ex);
                return ErrorResponse(ex, "Failed to retrieve payroll periods");
            }
        }

        [Http.HttpGet]
        [Http.Route("periods/{id:int}")]
        public async Task<IHttpActionResult> GetPayrollPeriodById(int id)
        {
            try
            {
                var period = await _payrollService.GetPayrollPeriodByIdAsync(id);
                if (period == null)
                    return NotFoundResponse("Payroll period not found");

                return SuccessResponse(period, "Payroll period retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payroll period {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve payroll period");
            }
        }

        [Http.HttpPost]
        [Http.Route("periods")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> CreatePayrollPeriod([Http.FromBody] PayrollPeriod model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                var id = await _payrollService.CreatePayrollPeriodAsync(model);
                return SuccessResponse(new { PeriodId = id }, "Payroll period created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating payroll period", ex);
                return ErrorResponse(ex, "Failed to create payroll period");
            }
        }

        [Http.HttpPut]
        [Http.Route("periods/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> UpdatePayrollPeriod(int id, [Http.FromBody] PayrollPeriod model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.PeriodId)
                    return BadRequestResponse("ID mismatch");

                model.UpdatedBy = GetCurrentUserId();
                var result = await _payrollService.UpdatePayrollPeriodAsync(model);
                return SuccessResponse(result, "Payroll period updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating payroll period {id}", ex);
                return ErrorResponse(ex, "Failed to update payroll period");
            }
        }

        [Http.HttpDelete]
        [Http.Route("periods/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollSetup)]
        public async Task<IHttpActionResult> DeletePayrollPeriod(int id)
        {
            try
            {
                var result = await _payrollService.DeletePayrollPeriodAsync(id);
                return SuccessResponse(new { Deleted = result }, "Payroll period deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting payroll period {id}", ex);
                return ErrorResponse(ex, "Failed to delete payroll period");
            }
        }

        [Http.HttpPost]
        [Http.Route("periods/check-overlap")]
        public async Task<IHttpActionResult> CheckPeriodOverlap([Http.FromBody] PeriodOverlapCheckRequest request)
        {
            try
            {
                var isOverlapping = await _payrollService.IsPeriodOverlappingAsync(request.StartDate, request.EndDate, request.ExcludeId);
                return SuccessResponse(new { IsOverlapping = isOverlapping }, "Overlap check completed");
            }
            catch (Exception ex)
            {
                _logger.Error("Error checking period overlap", ex);
                return ErrorResponse(ex, "Failed to check period overlap");
            }
        }

        #endregion

        #region Employee Salary Structure

        [Http.HttpGet]
        [Http.Route("salary-structure/employee/{employeeId:int}")]
        public async Task<IHttpActionResult> GetEmployeeSalaryStructure(int employeeId)
        {
            try
            {
                var structures = await _payrollService.GetEmployeeSalaryStructuresAsync(employeeId);
                return SuccessResponse(structures, "Salary structures retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching salary structure for employee {employeeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve salary structures");
            }
        }

        [Http.HttpGet]
        [Http.Route("salary-structure/view/{employeeId:int}")]
        public async Task<IHttpActionResult> GetEmployeeSalaryStructureView(int employeeId, DateTime? effectiveDate = null)
        {
            try
            {
                var view = await _payrollService.GetEmployeeSalaryStructureViewAsync(employeeId, effectiveDate);
                return SuccessResponse(view, "Salary structure view retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching salary structure view for employee {employeeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve salary structure view");
            }
        }

        [Http.HttpPost]
        [Http.Route("salary-structure/assign")]
        [JwtAuthentication(ErpRoles.SalaryManage)]
        public async Task<IHttpActionResult> AssignSalaryStructure([Http.FromBody] EmployeeSalaryStructureRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _payrollService.AssignSalaryStructureAsync(request);
                return SuccessResponse(result, "Salary structure assigned successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error assigning salary structure for employee {request.EmployeeId}", ex);
                return ErrorResponse(ex, "Failed to assign salary structure");
            }
        }

        [Http.HttpPut]
        [Http.Route("salary-structure/{id:int}")]
        [JwtAuthentication(ErpRoles.SalaryManage)]
        public async Task<IHttpActionResult> UpdateSalaryStructure(int id, [Http.FromBody] EmployeeSalaryStructure model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.Id)
                    return BadRequestResponse("ID mismatch");

                model.UpdatedBy = GetCurrentUserId();
                var result = await _payrollService.UpdateSalaryStructureAsync(model);
                return SuccessResponse(result, "Salary structure updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating salary structure {id}", ex);
                return ErrorResponse(ex, "Failed to update salary structure");
            }
        }

        [Http.HttpDelete]
        [Http.Route("salary-structure/{id:int}")]
        [JwtAuthentication(ErpRoles.SalaryManage)]
        public async Task<IHttpActionResult> DeleteSalaryStructure(int id)
        {
            try
            {
                var result = await _payrollService.DeleteSalaryStructureAsync(id);
                return SuccessResponse(new { Deleted = result }, "Salary structure deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting salary structure {id}", ex);
                return ErrorResponse(ex, "Failed to delete salary structure");
            }
        }

        #endregion

        #region Payroll Generation

        [Http.HttpPost]
        [Http.Route("generate")]
        [JwtAuthentication(ErpRoles.PayrollPrepare)]
        public async Task<IHttpActionResult> GeneratePayroll([Http.FromBody] GeneratePayrollRequest request)
        {
            try
            {
                var result = await _payrollService.GeneratePayrollAsync(request.PeriodId, request.EmployeeIds, GetCurrentUserId());
                return SuccessResponse(result, result.Message);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating payroll for period {request.PeriodId}", ex);
                return ErrorResponse(ex, "Failed to generate payroll");
            }
        }

        [Http.HttpPost]
        [Http.Route("regenerate/{periodId:int}")]
        [JwtAuthentication(ErpRoles.PayrollPrepare)]
        public async Task<IHttpActionResult> RegeneratePayroll(int periodId)
        {
            try
            {
                var result = await _payrollService.RegeneratePayrollAsync(periodId, GetCurrentUserId());
                return SuccessResponse(result, result ? "Payroll regenerated successfully" : "Failed to regenerate payroll");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error regenerating payroll for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to regenerate payroll");
            }
        }

        [Http.HttpPost]
        [Http.Route("lock-period/{periodId:int}")]
        [JwtAuthentication(ErpRoles.PayrollApprove)]
        public async Task<IHttpActionResult> LockPayrollPeriod(int periodId)
        {
            try
            {
                var result = await _payrollService.LockPayrollPeriodAsync(periodId);
                return SuccessResponse(result, result ? "Period locked successfully" : "Failed to lock period");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error locking period {periodId}", ex);
                return ErrorResponse(ex, "Failed to lock period");
            }
        }

        #endregion

        #region Payroll Workflow

        [Http.HttpPost]
        [Http.Route("{payrollId:int}/submit")]
        [JwtAuthentication(ErpRoles.PayrollPrepare)]
        public async Task<IHttpActionResult> SubmitPayroll(int payrollId)
        {
            try
            {
                var result = await _payrollService.SubmitPayrollAsync(payrollId, GetCurrentUserId());
                return SuccessResponse(result, "Payroll submitted for review");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error submitting payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to submit payroll");
            }
        }

        [Http.HttpPost]
        [Http.Route("{payrollId:int}/review")]
        [JwtAuthentication(ErpRoles.PayrollReview)]
        public async Task<IHttpActionResult> ReviewPayroll(int payrollId)
        {
            try
            {
                var userId = GetCurrentUserId();
                var result = await _payrollService.ReviewPayrollAsync(payrollId, userId);
                return SuccessResponse(result, result ? "Payroll reviewed successfully" : "Failed to review payroll");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error reviewing payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to review payroll");
            }
        }

        [Http.HttpPost]
        [Http.Route("{payrollId:int}/approve")]
        [JwtAuthentication(ErpRoles.PayrollApprove)]
        public async Task<IHttpActionResult> ApprovePayroll(int payrollId)
        {
            try
            {
                var userId = GetCurrentUserId();
                var result = await _payrollService.ApprovePayrollAsync(payrollId, userId);
                return SuccessResponse(result, result ? "Payroll approved successfully" : "Failed to approve payroll");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error approving payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to approve payroll");
            }
        }

        [Http.HttpPost]
        [Http.Route("{payrollId:int}/reject")]
        [JwtAuthentication(ErpRoles.PayrollReject)]
        public async Task<IHttpActionResult> RejectPayroll(int payrollId, [Http.FromBody] RejectPayrollRequest request)
        {
            try
            {
                var userId = GetCurrentUserId();
                var result = await _payrollService.RejectPayrollAsync(payrollId, userId, request.Remarks);
                return SuccessResponse(result, result ? "Payroll rejected successfully" : "Failed to reject payroll");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error rejecting payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to reject payroll");
            }
        }

        #endregion

        #region Payroll Query

        [Http.HttpGet]
        [Http.Route("payrolls/period/{periodId:int}")]
        public async Task<IHttpActionResult> GetPayrollsByPeriod(int periodId)
        {
            try
            {
                var payrolls = await _payrollService.GetPayrollsByPeriodIdAsync(periodId);
                return SuccessResponse(payrolls, "Payrolls retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payrolls for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve payrolls");
            }
        }

        [Http.HttpGet]
        [Http.Route("payrolls/employee/{employeeId:int}")]
        public async Task<IHttpActionResult> GetPayrollsByEmployee(int employeeId)
        {
            try
            {
                var payrolls = await _payrollService.GetPayrollsByEmployeeIdAsync(employeeId);
                return SuccessResponse(payrolls, "Payrolls retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payrolls for employee {employeeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve payrolls");
            }
        }

        [Http.HttpGet]
        [Http.Route("payrolls/{id:int}")]
        public async Task<IHttpActionResult> GetPayrollById(int id)
        {
            try
            {
                var payroll = await _payrollService.GetPayrollByIdAsync(id);
                if (payroll == null)
                    return NotFoundResponse("Payroll not found");

                return SuccessResponse(payroll, "Payroll retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payroll {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve payroll");
            }
        }

        [Http.HttpGet]
        [Http.Route("payrolls/{id:int}/details")]
        public async Task<IHttpActionResult> GetPayrollDetails(int id)
        {
            try
            {
                var details = await _payrollService.GetPayrollDetailsAsync(id);
                return SuccessResponse(details, "Payroll details retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payroll details for {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve payroll details");
            }
        }

        [Http.HttpGet]
        [Http.Route("payrolls/{id:int}/audit")]
        public async Task<IHttpActionResult> GetPayrollAuditTrail(int id)
        {
            try
            {
                var audit = await _payrollService.GetAuditTrailsAsync(id);
                return SuccessResponse(audit, "Audit trail retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching audit trail for {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve audit trail");
            }
        }

        [Http.HttpGet]
        [Http.Route("periods/{periodId:int}/summary")]
        public async Task<IHttpActionResult> GetPayrollSummary(int periodId)
        {
            try
            {
                var summary = await _payrollService.GetPayrollSummaryByPeriodAsync(periodId);
                return SuccessResponse(summary, "Payroll summary retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payroll summary for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve payroll summary");
            }
        }

        #endregion

        #region Employee Loans

        [Http.HttpGet]
        [Http.Route("loans/employee/{employeeId:int}")]
        public async Task<IHttpActionResult> GetEmployeeLoans(int employeeId)
        {
            try
            {
                var loans = await _payrollService.GetEmployeeLoansAsync(employeeId);
                return SuccessResponse(loans, "Loans retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching loans for employee {employeeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve loans");
            }
        }

        [Http.HttpGet]
        [Http.Route("loans/{id:int}")]
        public async Task<IHttpActionResult> GetLoanById(int id)
        {
            try
            {
                var loan = await _payrollService.GetEmployeeLoanByIdAsync(id);
                if (loan == null)
                    return NotFoundResponse("Loan not found");

                return SuccessResponse(loan, "Loan retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching loan {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve loan");
            }
        }

        [Http.HttpPost]
        [Http.Route("loans")]
        [JwtAuthentication(ErpRoles.LoanManage)]
        public async Task<IHttpActionResult> CreateLoan([Http.FromBody] EmployeeLoan model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                var id = await _payrollService.CreateEmployeeLoanAsync(model);
                return SuccessResponse(new { LoanId = id }, "Loan created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating loan", ex);
                return ErrorResponse(ex, "Failed to create loan");
            }
        }

        [Http.HttpPut]
        [Http.Route("loans/{id:int}")]
        [JwtAuthentication(ErpRoles.LoanManage)]
        public async Task<IHttpActionResult> UpdateLoan(int id, [Http.FromBody] EmployeeLoan model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.LoanId)
                    return BadRequestResponse("ID mismatch");

                model.UpdatedBy = GetCurrentUserId();
                var result = await _payrollService.UpdateEmployeeLoanAsync(model);
                return SuccessResponse(result, "Loan updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating loan {id}", ex);
                return ErrorResponse(ex, "Failed to update loan");
            }
        }

        [Http.HttpDelete]
        [Http.Route("loans/{id:int}")]
        [JwtAuthentication(ErpRoles.LoanManage)]
        public async Task<IHttpActionResult> DeleteLoan(int id)
        {
            try
            {
                var result = await _payrollService.DeleteEmployeeLoanAsync(id);
                return SuccessResponse(new { Deleted = result }, "Loan deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting loan {id}", ex);
                return ErrorResponse(ex, "Failed to delete loan");
            }
        }

        #endregion

        #region Salary Payments

        [Http.HttpGet]
        [Http.Route("payments/payroll/{payrollId:int}")]
        public async Task<IHttpActionResult> GetPaymentsByPayroll(int payrollId)
        {
            try
            {
                var payments = await _payrollService.GetSalaryPaymentsByPayrollIdAsync(payrollId);
                return SuccessResponse(payments, "Payments retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payments for payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to retrieve payments");
            }
        }

        [Http.HttpGet]
        [Http.Route("payments/{id:int}")]
        public async Task<IHttpActionResult> GetPaymentById(int id)
        {
            try
            {
                var payment = await _payrollService.GetSalaryPaymentByIdAsync(id);
                if (payment == null)
                    return NotFoundResponse("Payment not found");

                return SuccessResponse(payment, "Payment retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payment {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve payment");
            }
        }

        [Http.HttpPost]
        [Http.Route("payments/process")]
        [JwtAuthentication(ErpRoles.PayrollPay)]
        public async Task<IHttpActionResult> ProcessPayment([Http.FromBody] SalaryPaymentRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                request.CreatedBy = GetCurrentUserId();
                var result = await _payrollService.ProcessSalaryPaymentAsync(request.PayrollId, request);
                return SuccessResponse(result, "Payment processed successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error processing payment for payroll {request.PayrollId}", ex);
                return ErrorResponse(ex, "Failed to process payment");
            }
        }

        #endregion

        #region Reports

        [Http.HttpGet]
        [Http.Route("reports/payslip/{payrollId:int}")]
        public async Task<IHttpActionResult> GetPayslip(int payrollId)
        {
            try
            {
                var payroll = await _payrollService.GetPayrollByIdAsync(payrollId);
                if (payroll == null)
                    return NotFoundResponse("Payroll not found");

                var details = await _payrollService.GetPayrollDetailsAsync(payrollId);
                var result = new
                {
                    Payroll = payroll,
                    Details = details
                };
                return SuccessResponse(result, "Payslip data retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching payslip for payroll {payrollId}", ex);
                return ErrorResponse(ex, "Failed to retrieve payslip data");
            }
        }

        [Http.HttpGet]
        [Http.Route("reports/salary-sheet/{periodId:int}")]
        public async Task<IHttpActionResult> GetSalarySheet(int periodId)
        {
            try
            {
                var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
                if (period == null)
                    return NotFoundResponse("Period not found");

                var payrolls = await _payrollService.GetPayrollsByPeriodIdAsync(periodId);
                var summary = await _payrollService.GetPayrollSummaryByPeriodAsync(periodId);

                var result = new
                {
                    Period = period,
                    Summary = summary,
                    Payrolls = payrolls
                };
                return SuccessResponse(result, "Salary sheet data retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching salary sheet for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve salary sheet data");
            }
        }

        [Http.HttpGet]
        [Http.Route("reports/department-summary/{periodId:int}")]
        public async Task<IHttpActionResult> GetDepartmentSummary(int periodId)
        {
            try
            {
                var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
                if (period == null)
                    return NotFoundResponse("Period not found");

                var summary = await _payrollService.GetPayrollSummaryByPeriodAsync(periodId);
                return SuccessResponse(summary, "Department summary retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching department summary for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve department summary");
            }
        }

        [Http.HttpGet]
        [Http.Route("reports/tax-report/{periodId:int}")]
        public async Task<IHttpActionResult> GetTaxReport(int periodId)
        {
            try
            {
                var period = await _payrollService.GetPayrollPeriodByIdAsync(periodId);
                if (period == null)
                    return NotFoundResponse("Period not found");

                var data = await _payrollService.GetPayrollDetailsAsync(periodId);
                return SuccessResponse(data, "Tax report data retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching tax report for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve tax report data");
            }
        }

        #endregion

        #region Phase 2 - Overtime & Bonus

        [Http.HttpGet]
        [Http.Route("overtime/period/{periodId:int}")]
        public async Task<IHttpActionResult> GetOvertimeByPeriod(int periodId)
        {
            try
            {
                var entries = await _payrollService.GetOvertimeEntriesByPeriodAsync(periodId);
                return SuccessResponse(entries, "Overtime entries retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching overtime entries for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve overtime entries");
            }
        }

        [Http.HttpPost]
        [Http.Route("overtime")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> CreateOvertime([Http.FromBody] OvertimeEntry model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                var id = await _payrollService.AddOvertimeEntryAsync(model);
                return SuccessResponse(new { OvertimeId = id }, "Overtime entry created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating overtime entry", ex);
                return ErrorResponse(ex, "Failed to create overtime entry");
            }
        }

        [Http.HttpPut]
        [Http.Route("overtime/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> UpdateOvertime(int id, [Http.FromBody] OvertimeEntry model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.OvertimeId)
                    return BadRequestResponse("ID mismatch");

                var result = await _payrollService.UpdateOvertimeEntryAsync(model);
                return SuccessResponse(result, "Overtime entry updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating overtime entry {id}", ex);
                return ErrorResponse(ex, "Failed to update overtime entry");
            }
        }

        [Http.HttpDelete]
        [Http.Route("overtime/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> DeleteOvertime(int id)
        {
            try
            {
                var result = await _payrollService.DeleteOvertimeEntryAsync(id);
                return SuccessResponse(new { Deleted = result }, "Overtime entry deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting overtime entry {id}", ex);
                return ErrorResponse(ex, "Failed to delete overtime entry");
            }
        }

        [Http.HttpGet]
        [Http.Route("bonus/period/{periodId:int}")]
        public async Task<IHttpActionResult> GetBonusByPeriod(int periodId)
        {
            try
            {
                var entries = await _payrollService.GetBonusEntriesByPeriodAsync(periodId);
                return SuccessResponse(entries, "Bonus entries retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching bonus entries for period {periodId}", ex);
                return ErrorResponse(ex, "Failed to retrieve bonus entries");
            }
        }

        [Http.HttpPost]
        [Http.Route("bonus")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> CreateBonus([Http.FromBody] BonusEntry model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                var id = await _payrollService.AddBonusEntryAsync(model);
                return SuccessResponse(new { BonusId = id }, "Bonus entry created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating bonus entry", ex);
                return ErrorResponse(ex, "Failed to create bonus entry");
            }
        }

        [Http.HttpPut]
        [Http.Route("bonus/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> UpdateBonus(int id, [Http.FromBody] BonusEntry model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.BonusId)
                    return BadRequestResponse("ID mismatch");

                var result = await _payrollService.UpdateBonusEntryAsync(model);
                return SuccessResponse(result, "Bonus entry updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating bonus entry {id}", ex);
                return ErrorResponse(ex, "Failed to update bonus entry");
            }
        }

        [Http.HttpDelete]
        [Http.Route("bonus/{id:int}")]
        [JwtAuthentication(ErpRoles.PayrollEntries)]
        public async Task<IHttpActionResult> DeleteBonus(int id)
        {
            try
            {
                var result = await _payrollService.DeleteBonusEntryAsync(id);
                return SuccessResponse(new { Deleted = result }, "Bonus entry deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting bonus entry {id}", ex);
                return ErrorResponse(ex, "Failed to delete bonus entry");
            }
        }

        #endregion
    }

    #region Request/Response Models

    public class PeriodOverlapCheckRequest
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int? ExcludeId { get; set; }
    }

    public class RejectPayrollRequest
    {
        public string Remarks { get; set; }
    }

    #endregion
}