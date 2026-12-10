using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface IHRService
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

        // Location
        Task<IEnumerable<Location>> GetAllLocationsAsync();
        //Task<Location> GetLocationByIdAsync(int id);
        //Task<bool> CreateLocationAsync(Location location);
        //Task<bool> UpdateLocationAsync(Location location);
        //Task<bool> DeleteLocationAsync(int id);

        // Employee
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
        Task<IEnumerable<Employee>> GetEmployeesByDepartmentAsync(int departmentId);
        Task<IEnumerable<Department>> GetDepartmentsAsync();
        //Task<Department> GetDepartmentByIdAsync(int id);
        Task<IEnumerable<Designation>> GetDesignationsAsync();
        #endregion

        #region Leave Requests
        Task<IEnumerable<LeaveRequest>> GetLeaveRequestsAsync(int? employeeId, string status, DateTime? fromDate, DateTime? toDate);
        Task<LeaveRequest> GetLeaveRequestByIdAsync(int id);
        Task<int> ApplyLeaveAsync(LeaveRequest request);
        Task<bool> UpdateLeaveRequestAsync(LeaveRequest request);
        Task<bool> ApproveLeaveAsync(int id, Guid approverUserId, string remarks);
        Task<bool> RejectLeaveAsync(int id, Guid approverUserId, string remarks);
        Task<bool> CancelLeaveAsync(int id, Guid userId, string remarks);
        Task<bool> DeleteLeaveRequestAsync(int id);
        Task<IEnumerable<LeaveBalance>> GetLeaveBalancesAsync(int employeeId, int year);
        #endregion

        #region Attendance
        Task<IEnumerable<Attendance>> GetAttendanceAsync(DateTime fromDate, DateTime toDate, int? employeeId);
        Task<IEnumerable<Attendance>> GetDailyAttendanceSheetAsync(DateTime date);
        Task<int> SaveAttendanceAsync(List<Attendance> rows);
        Task<bool> DeleteAttendanceAsync(int attendanceId);
        Task<IEnumerable<AttendanceSummary>> GetAttendanceSummaryAsync(DateTime fromDate, DateTime toDate);

        // Salary profile (HRService.SalaryProfile.cs)
        Task<EmployeePaymentInfo> GetEmployeePaymentInfoAsync(int employeeId);
        /// <summary>Payment details for display: account / wallet numbers masked unless the role is in ErpRoles.BankAccountFull.</summary>
        Task<EmployeePaymentInfo> GetEmployeePaymentInfoForRoleAsync(int employeeId, string roleName);
        Task<bool> SaveEmployeePaymentInfoAsync(EmployeePaymentInfo info, Guid? userId);
        Task<bool> SetEmployeeTerminationAsync(int employeeId, DateTime? terminationDate, string reason, bool deactivate);
        #endregion
    }
}