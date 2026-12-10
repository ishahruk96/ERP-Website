using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using ERP.Web.Filters;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Employee salary profile (HR): bank / payment details, leaving date, salary structure history,
    /// payroll and payment history and the employee's change history from the audit log.
    /// </summary>
    public partial class HRController
    {
        private IPayrollService PayrollService => DependencyResolver.Current.GetService<IPayrollService>();
        private IAuditService AuditService => DependencyResolver.Current.GetService<IAuditService>();

        [CustomAuthorize(ErpRoles.SalaryView)]
        public async Task<ActionResult> EmployeeSalaryProfile(int id)
        {
            var employee = await _hrSrvce.GetEmployeeByIdAsync(id);
            if (employee == null)
            {
                TempData["ErrorMessage"] = "Employee not found.";
                return RedirectToAction("EmployeeList");
            }

            var payroll = PayrollService;
            ViewBag.PaymentInfo = await _hrSrvce.GetEmployeePaymentInfoForRoleAsync(id, GetCurrentRoleName());
            ViewBag.Structure = await payroll.GetEmployeeSalaryStructureViewAsync(id);
            ViewBag.StructureHistory = await payroll.GetSalaryStructureHistoryAsync(id);
            ViewBag.Payrolls = (await payroll.GetPaymentStatusAsync(new PayrollStatusFilter { EmployeeId = id })).ToList();
            ViewBag.Payments = (await payroll.GetSalaryPaymentRowsAsync(null, id, null, null, null)).ToList();
            ViewBag.Loans = (await payroll.GetLoansAsync(id, null)).ToList();
            ViewBag.Role = GetCurrentRoleName();
            try
            {
                ViewBag.Changes = (await AuditService.GetForRecordAsync(AuditModules.HR, "Employee", id)).ToList();
            }
            catch (Exception ex)
            {
                _logger.Warn("Employee change history unavailable", ex);
                ViewBag.Changes = new System.Collections.Generic.List<AuditLog>();
            }
            return View(employee);
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalaryManage)]
        public async Task<JsonResult> SaveEmployeePaymentInfo(EmployeePaymentInfo model)
        {
            try
            {
                await _hrSrvce.SaveEmployeePaymentInfoAsync(model, GetCurrentUserId());
                return Json(new { success = true, Success = true, message = "Payment details saved.", Message = "Payment details saved." });
            }
            catch (Exception ex)
            {
                if (!(ex is InvalidOperationException)) _logger.Error("Error saving employee payment info", ex);
                return Json(new { success = false, Success = false, message = ERP.Web.Filters.SafeError.Message(ex), Message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.HRManage)]
        public async Task<JsonResult> SetEmployeeTermination(int employeeId, DateTime? terminationDate, string reason, bool deactivate = true)
        {
            try
            {
                await _hrSrvce.SetEmployeeTerminationAsync(employeeId, terminationDate, reason, deactivate);
                var msg = terminationDate.HasValue ? "Leaving date saved." : "Leaving date removed; employee re-activated.";
                return Json(new { success = true, Success = true, message = msg, Message = msg });
            }
            catch (Exception ex)
            {
                if (!(ex is InvalidOperationException)) _logger.Error("Error saving termination", ex);
                return Json(new { success = false, Success = false, message = ERP.Web.Filters.SafeError.Message(ex), Message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }
    }
}
