using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    /// <summary>
    /// Leave management and attendance business rules.
    ///  - Leave days = calendar days in the range minus company holidays.
    ///  - A request may not overlap another pending / approved request of the same employee.
    ///  - Requested + approved + pending days may not exceed the leave type's MaxDaysPerYear (when set).
    ///  - Workflow: Pending -> Approved | Rejected;  Pending / Approved -> Cancelled.
    ///  - Approved UNPAID leave is deducted automatically by payroll generation.
    /// </summary>
    public partial class HRService
    {
        private static readonly string[] AttendanceStatuses = { "Present", "Absent", "Late", "HalfDay", "Leave", "Holiday" };

        /// <summary>Locations for the employee form dropdown (the repository method existed but was not exposed).</summary>
        public Task<IEnumerable<Location>> GetAllLocationsAsync()
        {
            return _hrRepository.GetAllLocationsAsync();
        }

        #region Leave Requests

        public Task<IEnumerable<LeaveRequest>> GetLeaveRequestsAsync(int? employeeId, string status, DateTime? fromDate, DateTime? toDate)
        {
            return _hrRepository.GetLeaveRequestsAsync(employeeId, status, fromDate, toDate);
        }

        public Task<LeaveRequest> GetLeaveRequestByIdAsync(int id)
        {
            return _hrRepository.GetLeaveRequestByIdAsync(id);
        }

        private async Task ValidateLeaveAsync(LeaveRequest request, int? excludeId)
        {
            if (request.EmployeeID <= 0) throw new InvalidOperationException("Employee is required.");
            if (request.LeaveTypeID <= 0) throw new InvalidOperationException("Leave type is required.");
            if (request.StartDate == default(DateTime) || request.EndDate == default(DateTime))
                throw new InvalidOperationException("Start and end date are required.");
            if (request.EndDate.Date < request.StartDate.Date)
                throw new InvalidOperationException("End date can not be before start date.");

            var leaveType = await _hrRepository.GetLeaveTypeByIdAsync(request.LeaveTypeID);
            if (leaveType == null) throw new InvalidOperationException("Leave type not found.");

            if (await _hrRepository.HasOverlappingLeaveAsync(request.EmployeeID, request.StartDate, request.EndDate, excludeId))
                throw new InvalidOperationException("The employee already has a pending or approved leave in this date range.");

            request.TotalDays = await _hrRepository.CountLeaveDaysAsync(request.StartDate, request.EndDate);
            if (request.TotalDays <= 0)
                throw new InvalidOperationException("The selected range contains only holidays.");

            if (leaveType.MaxDaysPerYear > 0)
            {
                var balance = (await _hrRepository.GetLeaveBalancesAsync(request.EmployeeID, request.StartDate.Year, excludeId))
                              .FirstOrDefault(b => b.LeaveTypeID == request.LeaveTypeID);
                var available = balance?.RemainingDays ?? leaveType.MaxDaysPerYear;
                if (request.TotalDays > available)
                    throw new InvalidOperationException($"Insufficient {leaveType.LeaveTypeName} balance: requested {request.TotalDays:0.#} day(s), available {available:0.#}.");
            }
        }

        public async Task<int> ApplyLeaveAsync(LeaveRequest request)
        {
            await ValidateLeaveAsync(request, null);
            return await _hrRepository.CreateLeaveRequestAsync(request);
        }

        public async Task<bool> UpdateLeaveRequestAsync(LeaveRequest request)
        {
            var existing = await _hrRepository.GetLeaveRequestByIdAsync(request.LeaveRequestID);
            if (existing == null) throw new InvalidOperationException("Leave request not found.");
            if (existing.Status != "Pending") throw new InvalidOperationException("Only pending requests can be edited.");

            await ValidateLeaveAsync(request, request.LeaveRequestID);
            return await _hrRepository.UpdateLeaveRequestAsync(request);
        }

        public async Task<bool> ApproveLeaveAsync(int id, Guid approverUserId, string remarks)
        {
            var existing = await _hrRepository.GetLeaveRequestByIdAsync(id);
            if (existing == null) throw new InvalidOperationException("Leave request not found.");
            if (existing.Status != "Pending") throw new InvalidOperationException($"Only pending requests can be approved (current: {existing.Status}).");

            // Re-check the balance at approval time (other requests may have been approved meanwhile)
            var leaveType = await _hrRepository.GetLeaveTypeByIdAsync(existing.LeaveTypeID);
            if (leaveType != null && leaveType.MaxDaysPerYear > 0)
            {
                var balance = (await _hrRepository.GetLeaveBalancesAsync(existing.EmployeeID, existing.StartDate.Year, id))
                              .FirstOrDefault(b => b.LeaveTypeID == existing.LeaveTypeID);
                var available = leaveType.MaxDaysPerYear - (balance?.UsedDays ?? 0);
                if ((existing.TotalDays ?? 0) > available)
                    throw new InvalidOperationException($"Insufficient balance to approve: available {available:0.#} day(s).");
            }

            var approverEmployeeId = await _hrRepository.GetEmployeeIdByUserIdAsync(approverUserId);
            if (approverEmployeeId.HasValue && approverEmployeeId.Value == existing.EmployeeID)
                throw new InvalidOperationException("You can not approve your own leave request.");

            var ok = await _hrRepository.SetLeaveRequestStatusAsync(id, "Approved", new[] { "Pending" }, approverEmployeeId, approverUserId, remarks);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "LeaveApproved", "LeaveRequest", id,
                    $"Leave of employee {existing.EmployeeID} {existing.StartDate:yyyy-MM-dd} - {existing.EndDate:yyyy-MM-dd} approved", new { existing.Status }, new { Status = "Approved", remarks });
            return ok;
        }

        public async Task<bool> RejectLeaveAsync(int id, Guid approverUserId, string remarks)
        {
            if (string.IsNullOrWhiteSpace(remarks))
                throw new InvalidOperationException("A reason is required to reject a leave request.");
            var approverEmployeeId = await _hrRepository.GetEmployeeIdByUserIdAsync(approverUserId);
            var ok = await _hrRepository.SetLeaveRequestStatusAsync(id, "Rejected", new[] { "Pending" }, approverEmployeeId, approverUserId, remarks);
            if (!ok) throw new InvalidOperationException("Only pending requests can be rejected.");
            await _audit.LogAsync(AuditModules.HR, "LeaveRejected", "LeaveRequest", id, "Leave request rejected: " + remarks);
            return true;
        }

        public async Task<bool> CancelLeaveAsync(int id, Guid userId, string remarks)
        {
            var ok = await _hrRepository.SetLeaveRequestStatusAsync(id, "Cancelled", new[] { "Pending", "Approved" }, null, userId, remarks);
            if (!ok) throw new InvalidOperationException("Only pending or approved requests can be cancelled.");
            await _audit.LogAsync(AuditModules.HR, "LeaveCancelled", "LeaveRequest", id, "Leave request cancelled: " + remarks);
            return true;
        }

        public async Task<bool> DeleteLeaveRequestAsync(int id)
        {
            var ok = await _hrRepository.DeleteLeaveRequestAsync(id);
            if (!ok) throw new InvalidOperationException("Only pending requests can be deleted. Cancel approved requests instead.");
            return true;
        }

        public Task<IEnumerable<LeaveBalance>> GetLeaveBalancesAsync(int employeeId, int year)
        {
            return _hrRepository.GetLeaveBalancesAsync(employeeId, year);
        }

        #endregion

        #region Attendance

        public Task<IEnumerable<Attendance>> GetAttendanceAsync(DateTime fromDate, DateTime toDate, int? employeeId)
        {
            if (toDate < fromDate) throw new InvalidOperationException("To date can not be before from date.");
            return _hrRepository.GetAttendanceAsync(fromDate, toDate, employeeId);
        }

        public Task<IEnumerable<Attendance>> GetDailyAttendanceSheetAsync(DateTime date)
        {
            return _hrRepository.GetDailyAttendanceSheetAsync(date);
        }

        public async Task<int> SaveAttendanceAsync(List<Attendance> rows)
        {
            if (rows == null || !rows.Any()) throw new InvalidOperationException("Nothing to save.");

            var toSave = new List<Attendance>();
            foreach (var r in rows.Where(r => !string.IsNullOrWhiteSpace(r.Status)))
            {
                if (!AttendanceStatuses.Contains(r.Status))
                    throw new InvalidOperationException($"Invalid attendance status '{r.Status}'.");
                if (r.AttendanceDate.Date > DateTime.Today)
                    throw new InvalidOperationException("Attendance can not be recorded for a future date.");
                var postedPeriod = await _hrRepository.GetPostedPayrollPeriodForDateAsync(r.EmployeeID, r.AttendanceDate);
                if (postedPeriod != null)
                    throw new InvalidOperationException($"{r.EmployeeName ?? ("Employee " + r.EmployeeID)}: payroll '{postedPeriod}' is already approved; attendance of {r.AttendanceDate:dd MMM yyyy} can no longer be changed.");

                // Times are entered as time-of-day; anchor them to the attendance date
                if (r.CheckInTime.HasValue) r.CheckInTime = r.AttendanceDate.Date + r.CheckInTime.Value.TimeOfDay;
                if (r.CheckOutTime.HasValue) r.CheckOutTime = r.AttendanceDate.Date + r.CheckOutTime.Value.TimeOfDay;

                if (r.CheckInTime.HasValue && r.CheckOutTime.HasValue)
                {
                    if (r.CheckOutTime < r.CheckInTime)
                        throw new InvalidOperationException($"{r.EmployeeName ?? ("Employee " + r.EmployeeID)}: check-out is before check-in.");
                    r.WorkHours = Math.Round((decimal)(r.CheckOutTime.Value - r.CheckInTime.Value).TotalHours, 2);
                }
                else
                {
                    r.WorkHours = null;
                }

                if (r.Status == "Absent" || r.Status == "Leave" || r.Status == "Holiday")
                {
                    r.CheckInTime = null;
                    r.CheckOutTime = null;
                    r.WorkHours = null;
                }
                toSave.Add(r);
            }

            if (!toSave.Any()) throw new InvalidOperationException("Select a status for at least one employee.");
            var saved = await _hrRepository.SaveAttendanceAsync(toSave);
            await _audit.LogAsync(AuditModules.HR, "AttendanceSaved", "Attendance", toSave.First().AttendanceDate.ToString("yyyy-MM-dd"),
                $"Attendance saved for {saved} employee(s)", null,
                toSave.Select(r => new { r.EmployeeID, Date = r.AttendanceDate.ToString("yyyy-MM-dd"), r.Status, r.CheckInTime, r.CheckOutTime, r.Source }));
            return saved;
        }

        public async Task<bool> DeleteAttendanceAsync(int attendanceId)
        {
            var ok = await _hrRepository.DeleteAttendanceAsync(attendanceId);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "AttendanceDeleted", "Attendance", attendanceId, "Attendance record deleted");
            return ok;
        }

        public Task<IEnumerable<AttendanceSummary>> GetAttendanceSummaryAsync(DateTime fromDate, DateTime toDate)
        {
            return _hrRepository.GetAttendanceSummaryAsync(fromDate, toDate);
        }

        #endregion
    }
}
