using Dapper;
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>
    /// Leave requests and attendance (tables hr.LeaveRequests / hr.Attendance existed without any code).
    /// </summary>
    public partial class HRRepository
    {
        #region Leave Requests

        private const string LeaveSelectSql = @"
            SELECT lr.LeaveRequestID, lr.EmployeeID, lr.LeaveTypeID, lr.StartDate, lr.EndDate, lr.Reason, lr.Status,
                   lr.ApprovedBy, lr.RequestedDate, lr.TotalDays, lr.ApprovedOn, lr.ApproverRemarks, lr.ApprovedByUser,
                   ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS EmployeeName, e.EmployeeCode,
                   lt.LeaveTypeName, ISNULL(lt.IsPaid, 1) AS IsPaid
            FROM hr.LeaveRequests lr
            INNER JOIN hr.Employees e ON e.EmployeeID = lr.EmployeeID
            INNER JOIN hr.LeaveTypes lt ON lt.LeaveTypeID = lr.LeaveTypeID";

        public async Task<IEnumerable<LeaveRequest>> GetLeaveRequestsAsync(int? employeeId, string status, DateTime? fromDate, DateTime? toDate)
        {
            using (var conn = CreateConnection())
            {
                return await conn.QueryAsync<LeaveRequest>(LeaveSelectSql + @"
                    WHERE (@employeeId IS NULL OR lr.EmployeeID = @employeeId)
                      AND (@status IS NULL OR lr.Status = @status)
                      AND (@fromDate IS NULL OR lr.EndDate >= @fromDate)
                      AND (@toDate IS NULL OR lr.StartDate <= @toDate)
                    ORDER BY lr.RequestedDate DESC, lr.LeaveRequestID DESC",
                    new { employeeId, status = string.IsNullOrEmpty(status) ? null : status, fromDate, toDate });
            }
        }

        public async Task<LeaveRequest> GetLeaveRequestByIdAsync(int id)
        {
            using (var conn = CreateConnection())
                return await conn.QueryFirstOrDefaultAsync<LeaveRequest>(LeaveSelectSql + " WHERE lr.LeaveRequestID = @id", new { id });
        }

        public async Task<int> CreateLeaveRequestAsync(LeaveRequest request)
        {
            using (var conn = CreateConnection())
            {
                return await conn.ExecuteScalarAsync<int>(@"
                    INSERT INTO hr.LeaveRequests (EmployeeID, LeaveTypeID, StartDate, EndDate, Reason, Status, RequestedDate, TotalDays)
                    VALUES (@EmployeeID, @LeaveTypeID, @StartDate, @EndDate, @Reason, 'Pending', GETDATE(), @TotalDays);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);", request);
            }
        }

        public async Task<bool> UpdateLeaveRequestAsync(LeaveRequest request)
        {
            using (var conn = CreateConnection())
            {
                var rows = await conn.ExecuteAsync(@"
                    UPDATE hr.LeaveRequests
                    SET EmployeeID = @EmployeeID, LeaveTypeID = @LeaveTypeID, StartDate = @StartDate, EndDate = @EndDate,
                        Reason = @Reason, TotalDays = @TotalDays
                    WHERE LeaveRequestID = @LeaveRequestID AND Status = 'Pending'", request);
                return rows > 0;
            }
        }

        /// <summary>Changes status only when the request is currently in one of <paramref name="fromStatuses"/>.</summary>
        public async Task<bool> SetLeaveRequestStatusAsync(int id, string newStatus, string[] fromStatuses, int? approverEmployeeId, Guid? approverUserId, string remarks)
        {
            using (var conn = CreateConnection())
            {
                var rows = await conn.ExecuteAsync(@"
                    UPDATE hr.LeaveRequests
                    SET Status = @newStatus,
                        ApprovedBy = CASE WHEN @newStatus IN ('Approved','Rejected') THEN @approverEmployeeId ELSE ApprovedBy END,
                        ApprovedByUser = CASE WHEN @newStatus IN ('Approved','Rejected') THEN @approverUserId ELSE ApprovedByUser END,
                        ApprovedOn = CASE WHEN @newStatus IN ('Approved','Rejected') THEN GETDATE() ELSE ApprovedOn END,
                        ApproverRemarks = ISNULL(@remarks, ApproverRemarks)
                    WHERE LeaveRequestID = @id AND Status IN @fromStatuses",
                    new { id, newStatus, fromStatuses, approverEmployeeId, approverUserId, remarks });
                return rows > 0;
            }
        }

        public async Task<bool> DeleteLeaveRequestAsync(int id)
        {
            using (var conn = CreateConnection())
                return await conn.ExecuteAsync("DELETE FROM hr.LeaveRequests WHERE LeaveRequestID = @id AND Status = 'Pending'", new { id }) > 0;
        }

        public async Task<bool> HasOverlappingLeaveAsync(int employeeId, DateTime startDate, DateTime endDate, int? excludeId)
        {
            using (var conn = CreateConnection())
            {
                return await conn.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM hr.LeaveRequests
                    WHERE EmployeeID = @employeeId AND Status IN ('Pending','Approved')
                      AND StartDate <= @endDate AND EndDate >= @startDate
                      AND (@excludeId IS NULL OR LeaveRequestID <> @excludeId)",
                    new { employeeId, startDate = startDate.Date, endDate = endDate.Date, excludeId }) > 0;
            }
        }

        /// <summary>Number of days between two dates (inclusive) that are not company holidays.</summary>
        public async Task<decimal> CountLeaveDaysAsync(DateTime startDate, DateTime endDate)
        {
            using (var conn = CreateConnection())
            {
                var holidays = await conn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(DISTINCT HolidayDate) FROM hr.Holidays WHERE HolidayDate BETWEEN @s AND @e",
                    new { s = startDate.Date, e = endDate.Date });
                return (decimal)((endDate.Date - startDate.Date).TotalDays + 1) - holidays;
            }
        }

        public async Task<IEnumerable<LeaveBalance>> GetLeaveBalancesAsync(int employeeId, int year, int? excludeRequestId = null)
        {
            using (var conn = CreateConnection())
            {
                return await conn.QueryAsync<LeaveBalance>(@"
                    SELECT lt.LeaveTypeID, lt.LeaveTypeName, ISNULL(lt.IsPaid, 1) AS IsPaid, ISNULL(lt.MaxDaysPerYear, 0) AS MaxDaysPerYear,
                           ISNULL(SUM(CASE WHEN lr.Status = 'Approved' THEN ISNULL(lr.TotalDays, DATEDIFF(DAY, lr.StartDate, lr.EndDate) + 1) END), 0) AS UsedDays,
                           ISNULL(SUM(CASE WHEN lr.Status = 'Pending'  THEN ISNULL(lr.TotalDays, DATEDIFF(DAY, lr.StartDate, lr.EndDate) + 1) END), 0) AS PendingDays
                    FROM hr.LeaveTypes lt
                    LEFT JOIN hr.LeaveRequests lr ON lr.LeaveTypeID = lt.LeaveTypeID
                         AND lr.EmployeeID = @employeeId
                         AND YEAR(lr.StartDate) = @year
                         AND (@excludeRequestId IS NULL OR lr.LeaveRequestID <> @excludeRequestId)
                    GROUP BY lt.LeaveTypeID, lt.LeaveTypeName, lt.IsPaid, lt.MaxDaysPerYear
                    ORDER BY lt.LeaveTypeName", new { employeeId, year, excludeRequestId });
            }
        }

        public async Task<int?> GetEmployeeIdByUserIdAsync(Guid userId)
        {
            using (var conn = CreateConnection())
                return await conn.QueryFirstOrDefaultAsync<int?>("SELECT TOP 1 EmployeeID FROM hr.Employees WHERE UserId = @userId", new { userId });
        }

        #endregion

        #region Attendance

        public async Task<IEnumerable<Attendance>> GetAttendanceAsync(DateTime fromDate, DateTime toDate, int? employeeId)
        {
            using (var conn = CreateConnection())
            {
                return await conn.QueryAsync<Attendance>(@"
                    SELECT a.AttendanceID, a.EmployeeID, a.AttendanceDate, a.CheckInTime, a.CheckOutTime, a.Status, a.Remarks, a.WorkHours,
                           ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS EmployeeName, e.EmployeeCode, d.DepartmentName
                    FROM hr.Attendance a
                    INNER JOIN hr.Employees e ON e.EmployeeID = a.EmployeeID
                    LEFT JOIN hr.Departments d ON d.DepartmentID = e.DepartmentID
                    WHERE a.AttendanceDate BETWEEN @fromDate AND @toDate
                      AND (@employeeId IS NULL OR a.EmployeeID = @employeeId)
                    ORDER BY a.AttendanceDate DESC, e.FirstName",
                    new { fromDate = fromDate.Date, toDate = toDate.Date, employeeId });
            }
        }

        /// <summary>
        /// Daily sheet: every active employee with the attendance recorded for that date (if any).
        /// Employees on approved leave default to 'Leave'.
        /// </summary>
        public async Task<IEnumerable<Attendance>> GetDailyAttendanceSheetAsync(DateTime date)
        {
            using (var conn = CreateConnection())
            {
                return await conn.QueryAsync<Attendance>(@"
                    SELECT ISNULL(a.AttendanceID, 0) AS AttendanceID, e.EmployeeID, @date AS AttendanceDate,
                           a.CheckInTime, a.CheckOutTime,
                           COALESCE(a.Status,
                                    CASE WHEN EXISTS (SELECT 1 FROM hr.LeaveRequests lr WHERE lr.EmployeeID = e.EmployeeID AND lr.Status = 'Approved' AND @date BETWEEN lr.StartDate AND lr.EndDate) THEN 'Leave'
                                         WHEN EXISTS (SELECT 1 FROM hr.Holidays h WHERE h.HolidayDate = @date) THEN 'Holiday'
                                         ELSE NULL END) AS Status,
                           a.Remarks, a.WorkHours,
                           ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS EmployeeName, e.EmployeeCode, d.DepartmentName
                    FROM hr.Employees e
                    LEFT JOIN hr.Attendance a ON a.EmployeeID = e.EmployeeID AND a.AttendanceDate = @date
                    LEFT JOIN hr.Departments d ON d.DepartmentID = e.DepartmentID
                    WHERE ISNULL(e.IsActive, 1) = 1 AND (e.HireDate IS NULL OR e.HireDate <= @date)
                    ORDER BY d.DepartmentName, e.FirstName", new { date = date.Date });
            }
        }

        /// <summary>Insert or update attendance rows (one per employee and date).</summary>
        public async Task<int> SaveAttendanceAsync(IEnumerable<Attendance> rows)
        {
            using (var conn = CreateConnection())
            {
                await conn.OpenAsync();
                using (var tran = conn.BeginTransaction())
                {
                    int count = 0;
                    foreach (var r in rows)
                    {
                        count += await conn.ExecuteAsync(@"
                            IF EXISTS (SELECT 1 FROM hr.Attendance WHERE EmployeeID = @EmployeeID AND AttendanceDate = @AttendanceDate)
                                -- an existing record that changes is a correction: keep who changed it and when
                                UPDATE hr.Attendance
                                SET Source = CASE WHEN Status <> @Status
                                                    OR ISNULL(CheckInTime, '19000101') <> ISNULL(@CheckInTime, '19000101')
                                                    OR ISNULL(CheckOutTime, '19000101') <> ISNULL(@CheckOutTime, '19000101')
                                                  THEN 'Correction' ELSE ISNULL(Source, @Source) END,
                                    UpdatedBy = @UpdatedBy, UpdatedDate = GETDATE(),
                                    CheckInTime = @CheckInTime, CheckOutTime = @CheckOutTime, Status = @Status, Remarks = @Remarks, WorkHours = @WorkHours
                                WHERE EmployeeID = @EmployeeID AND AttendanceDate = @AttendanceDate;
                            ELSE
                                INSERT INTO hr.Attendance (EmployeeID, AttendanceDate, CheckInTime, CheckOutTime, Status, Remarks, WorkHours, Source, UpdatedBy, UpdatedDate)
                                VALUES (@EmployeeID, @AttendanceDate, @CheckInTime, @CheckOutTime, @Status, @Remarks, @WorkHours, @Source, @UpdatedBy, GETDATE());",
                            new { r.EmployeeID, AttendanceDate = r.AttendanceDate.Date, r.CheckInTime, r.CheckOutTime, r.Status, r.Remarks, r.WorkHours,
                                  Source = string.IsNullOrWhiteSpace(r.Source) ? "Manual" : r.Source, r.UpdatedBy }, tran) > 0 ? 1 : 0;
                    }
                    tran.Commit();
                    return count;
                }
            }
        }

        public async Task<bool> DeleteAttendanceAsync(int attendanceId)
        {
            using (var conn = CreateConnection())
                return await conn.ExecuteAsync("DELETE FROM hr.Attendance WHERE AttendanceID = @attendanceId", new { attendanceId }) > 0;
        }

        public async Task<IEnumerable<AttendanceSummary>> GetAttendanceSummaryAsync(DateTime fromDate, DateTime toDate)
        {
            using (var conn = CreateConnection())
            {
                return await conn.QueryAsync<AttendanceSummary>(@"
                    SELECT e.EmployeeID, ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS EmployeeName, e.EmployeeCode,
                           SUM(CASE WHEN a.Status = 'Present' THEN 1 ELSE 0 END) AS PresentDays,
                           SUM(CASE WHEN a.Status = 'Late'    THEN 1 ELSE 0 END) AS LateDays,
                           SUM(CASE WHEN a.Status = 'HalfDay' THEN 1 ELSE 0 END) AS HalfDays,
                           SUM(CASE WHEN a.Status = 'Absent'  THEN 1 ELSE 0 END) AS AbsentDays,
                           SUM(CASE WHEN a.Status = 'Leave'   THEN 1 ELSE 0 END) AS LeaveDays,
                           ISNULL(SUM(a.WorkHours), 0) AS TotalWorkHours
                    FROM hr.Employees e
                    LEFT JOIN hr.Attendance a ON a.EmployeeID = e.EmployeeID AND a.AttendanceDate BETWEEN @fromDate AND @toDate
                    WHERE ISNULL(e.IsActive, 1) = 1
                    GROUP BY e.EmployeeID, e.FirstName, e.LastName, e.EmployeeCode
                    ORDER BY e.FirstName", new { fromDate = fromDate.Date, toDate = toDate.Date });
            }
        }

        #endregion
    }
}
