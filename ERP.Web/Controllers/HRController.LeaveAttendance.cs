using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>Leave requests and attendance (HR).</summary>
    public partial class HRController
    {
        /// <summary>Used by EmployeeCreate / EmployeeEdit to fill the Location dropdown.</summary>
        [HttpGet]
        public async Task<JsonResult> GetLocations()
        {
            try
            {
                var data = await _hrSrvce.GetAllLocationsAsync();
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetLocations Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        #region Leave Requests

        public ActionResult LeaveRequestList() { return View(); }

        [HttpGet]
        public async Task<JsonResult> GetLeaveRequests(int? employeeId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            try
            {
                var data = await _hrSrvce.GetLeaveRequestsAsync(employeeId, status, fromDate, toDate);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetLeaveRequests Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetLeaveRequest(int id)
        {
            var data = await _hrSrvce.GetLeaveRequestByIdAsync(id);
            return Json(new { success = data != null, data }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetLeaveBalances(int employeeId, int? year = null)
        {
            try
            {
                var data = await _hrSrvce.GetLeaveBalancesAsync(employeeId, year ?? DateTime.Today.Year);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> SaveLeaveRequest(LeaveRequest model)
        {
            try
            {
                if (model.LeaveRequestID > 0)
                {
                    await _hrSrvce.UpdateLeaveRequestAsync(model);
                    return Json(new { success = true, message = "Leave request updated." });
                }
                var id = await _hrSrvce.ApplyLeaveAsync(model);
                return Json(new { success = true, id, message = "Leave request submitted." });
            }
            catch (Exception ex)
            {
                _logger.Error("SaveLeaveRequest Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> ChangeLeaveStatus(int id, string action, string remarks)
        {
            try
            {
                var userId = GetCurrentUserId();
                switch ((action ?? "").ToLowerInvariant())
                {
                    case "approve": await _hrSrvce.ApproveLeaveAsync(id, userId, remarks); break;
                    case "reject": await _hrSrvce.RejectLeaveAsync(id, userId, remarks); break;
                    case "cancel": await _hrSrvce.CancelLeaveAsync(id, userId, remarks); break;
                    case "delete": await _hrSrvce.DeleteLeaveRequestAsync(id); break;
                    default: return Json(new { success = false, message = "Unknown action." });
                }
                return Json(new { success = true, message = "Leave request updated." });
            }
            catch (Exception ex)
            {
                _logger.Error($"ChangeLeaveStatus {action} Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Attendance

        public ActionResult Attendance() { return View(); }

        [HttpGet]
        public async Task<JsonResult> GetAttendanceSheet(DateTime? date = null)
        {
            try
            {
                var data = await _hrSrvce.GetDailyAttendanceSheetAsync(date ?? DateTime.Today);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetAttendanceSheet Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAttendanceSummary(DateTime fromDate, DateTime toDate)
        {
            try
            {
                var data = await _hrSrvce.GetAttendanceSummaryAsync(fromDate, toDate);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAttendanceRecords(DateTime fromDate, DateTime toDate, int? employeeId = null)
        {
            try
            {
                var data = await _hrSrvce.GetAttendanceAsync(fromDate, toDate, employeeId);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> SaveAttendance(List<Attendance> rows)
        {
            try
            {
                var count = await _hrSrvce.SaveAttendanceAsync(rows);
                return Json(new { success = true, message = $"{count} attendance record(s) saved." });
            }
            catch (Exception ex)
            {
                _logger.Error("SaveAttendance Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion
    }
}
