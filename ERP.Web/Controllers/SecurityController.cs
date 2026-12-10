using ERP.Common.Models;
using ERP.Common.Security;
using ERP.Service.Implementations;
using ERP.Web.Filters;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Security pages linked from the Security menu. Audit logs are read-only and restricted to
    /// SuperAdmin and Auditor; there is no action that changes or deletes an audit record.
    /// </summary>
    public class SecurityController : BaseController
    {
        private readonly IAuditService _auditService;

        public SecurityController(IAuditService auditService)
        {
            _auditService = auditService;
        }

        [CustomAuthorize(ErpRoles.AuditView)]
        public async Task<ActionResult> AuditLogs()
        {
            ViewBag.Modules = new[] { AuditModules.Security, AuditModules.HR, AuditModules.Payroll, AuditModules.Accounting, AuditModules.Transaction };
            ViewBag.Actions = (await _auditService.GetActionsAsync()).ToList();
            return View();
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.AuditView)]
        public async Task<JsonResult> GetAuditLogs(AuditLogFilter filter)
        {
            try
            {
                filter = filter ?? new AuditLogFilter();
                // "Action" collides with the MVC route value {action} (= "GetAuditLogs"); read it from the query string only.
                filter.Action = Request.QueryString["Action"];
                var result = await _auditService.SearchAsync(filter);
                return Json(new
                {
                    success = true,
                    total = result.Total,
                    data = result.Rows.Select(r => new
                    {
                        r.AuditLogID,
                        EventTime = r.EventTime.ToString("yyyy-MM-dd HH:mm:ss"),
                        r.UserName,
                        r.RoleName,
                        r.Module,
                        r.Action,
                        r.EntityName,
                        r.RecordId,
                        r.Description,
                        r.OldValues,
                        r.NewValues,
                        r.IsSuccess,
                        r.IPAddress
                    })
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading audit logs", ex);
                return Json(new { success = false, message = "Audit logs could not be loaded. Has database script 04 been run?" }, JsonRequestBehavior.AllowGet);
            }
        }

        /// <summary>The signed-in user's own account summary and recent sign-ins.</summary>
        public async Task<ActionResult> MyProfile()
        {
            ViewBag.UserName = GetCurrentUserName();
            ViewBag.RoleName = GetCurrentRoleName();
            try
            {
                var logins = await _auditService.SearchAsync(new AuditLogFilter
                {
                    Module = AuditModules.Security,
                    UserId = GetCurrentUserId(),
                    PageSize = 10
                });
                ViewBag.RecentActivity = logins.Rows.ToList();
            }
            catch (Exception ex)
            {
                _logger.Warn("Recent activity unavailable", ex);
                ViewBag.RecentActivity = new System.Collections.Generic.List<AuditLog>();
            }
            return View();
        }
    }
}
