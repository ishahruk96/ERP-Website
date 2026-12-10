using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IHRRepository
    {
        Task<IEnumerable<Department>> GetAllDepartmentsAsync();
        Task<Department> GetDepartmentByIdAsync(int id);
        Task<bool> CreateDepartmentAsync(Department department);
        Task<bool> UpdateDepartmentAsync(Department department);
        Task<bool> DeleteDepartmentAsync(int id);


        Task<IEnumerable<Designation>> GetAllDesignationsAsync();
        Task<Designation> GetDesignationByIdAsync(int id);
        Task<bool> CreateDesignationAsync(Designation model);
        Task<bool> UpdateDesignationAsync(Designation model);
        Task<bool> DeleteDesignationAsync(int id);


        // ---------------- Location ----------------
        Task<IEnumerable<Location>> GetAllLocationsAsync();
        //Task<Location> GetLocationByIdAsync(int id);
        //Task<bool> CreateLocationAsync(Location location);
        //Task<bool> UpdateLocationAsync(Location location);
        //Task<bool> DeleteLocationAsync(int id);

        // ---------------- Employee ----------------
        Task<IEnumerable<EmployeeFullModel>> GetAllEmployeesAsync();
        Task<EmployeeFullModel> GetEmployeeByIdAsync(int id);
        Task<bool> CreateEmployeeFullAsync(EmployeeFullModel model);
        Task<bool> UpdateEmployeeFullAsync(EmployeeFullModel model);
        Task<bool> DeleteEmployeeAsync(int id);
        Task<IEnumerable<EmployeeDocument>> GetDocumentsByEmployeeIdAsync(int employeeId);

        // Job Posting
        Task<IEnumerable<JobPosting>> GetAllJobPostingsAsync();
        Task<JobPosting> GetJobPostingByIdAsync(int id);
        Task<bool> CreateJobPostingAsync(JobPosting job);
        Task<bool> UpdateJobPostingAsync(JobPosting job);
        Task<bool> DeleteJobPostingAsync(int id);


        // Applicants
        Task<IEnumerable<Applicant>> GetAllApplicantsAsync();
        Task<Applicant> GetApplicantByIdAsync(int id);
        Task<bool> CreateApplicantAsync(Applicant applicant);
        Task<bool> UpdateApplicantAsync(Applicant applicant);
        Task<bool> DeleteApplicantAsync(int id);


        // Leave Types
        Task<IEnumerable<LeaveType>> GetAllLeaveTypesAsync();
        Task<LeaveType> GetLeaveTypeByIdAsync(int id);
        Task<bool> CreateLeaveTypeAsync(LeaveType leaveType);
        Task<bool> UpdateLeaveTypeAsync(LeaveType leaveType);
        Task<bool> DeleteLeaveTypeAsync(int id);


        // Holidays
        Task<IEnumerable<Holiday>> GetAllHolidaysAsync();
        Task<Holiday> GetHolidayByIdAsync(int id);
        Task<bool> CreateHolidayAsync(Holiday holiday);
        Task<bool> UpdateHolidayAsync(Holiday holiday);
        Task<bool> DeleteHolidayAsync(int id);


        //Interviews
        Task<IEnumerable<Interview>> GetAllInterviewsAsync();
        Task<Interview> GetInterviewByIdAsync(int id);
        Task<bool> CreateInterviewAsync(Interview interview);
        Task<bool> UpdateInterviewAsync(Interview interview);
        Task<bool> DeleteInterviewAsync(int id);

        #region new for payroll
        //Task<Employee> GetEmployeeByIdAsync(int id);
        Task<IEnumerable<Employee>> GetActiveEmployeesAsync();
        Task<IEnumerable<Employee>> GetEmployeesByIdsAsync(List<int> employeeIds);

        // Salary profile (HRRepository.SalaryProfile.cs)
        Task<EmployeePaymentInfo> GetEmployeePaymentInfoAsync(int employeeId);
        Task<bool> SaveEmployeePaymentInfoAsync(EmployeePaymentInfo info);
        Task<bool> UpdateEmployeeTerminationAsync(int employeeId, DateTime? terminationDate, string reason, bool deactivate);
        Task<int> CountEmployeeCodeAsync(string employeeCode, int excludeEmployeeId);
        Task<string> GetPostedPayrollPeriodForDateAsync(int employeeId, DateTime date);
        Task<IEnumerable<Employee>> GetEmployeesByDepartmentAsync(int departmentId);
        Task<IEnumerable<Department>> GetDepartmentsAsync();
        //Task<Department> GetDepartmentByIdAsync(int id);
        Task<IEnumerable<Designation>> GetDesignationsAsync();
        #endregion

        #region Leave Requests
        Task<IEnumerable<LeaveRequest>> GetLeaveRequestsAsync(int? employeeId, string status, DateTime? fromDate, DateTime? toDate);
        Task<LeaveRequest> GetLeaveRequestByIdAsync(int id);
        Task<int> CreateLeaveRequestAsync(LeaveRequest request);
        Task<bool> UpdateLeaveRequestAsync(LeaveRequest request);
        Task<bool> SetLeaveRequestStatusAsync(int id, string newStatus, string[] fromStatuses, int? approverEmployeeId, Guid? approverUserId, string remarks);
        Task<bool> DeleteLeaveRequestAsync(int id);
        Task<bool> HasOverlappingLeaveAsync(int employeeId, DateTime startDate, DateTime endDate, int? excludeId);
        Task<decimal> CountLeaveDaysAsync(DateTime startDate, DateTime endDate);
        Task<IEnumerable<LeaveBalance>> GetLeaveBalancesAsync(int employeeId, int year, int? excludeRequestId = null);
        Task<int?> GetEmployeeIdByUserIdAsync(Guid userId);
        #endregion

        #region Attendance
        Task<IEnumerable<Attendance>> GetAttendanceAsync(DateTime fromDate, DateTime toDate, int? employeeId);
        Task<IEnumerable<Attendance>> GetDailyAttendanceSheetAsync(DateTime date);
        Task<int> SaveAttendanceAsync(IEnumerable<Attendance> rows);
        Task<bool> DeleteAttendanceAsync(int attendanceId);
        Task<IEnumerable<AttendanceSummary>> GetAttendanceSummaryAsync(DateTime fromDate, DateTime toDate);
        #endregion
    }
}
