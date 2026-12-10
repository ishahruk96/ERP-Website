using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public partial class HRService : IHRService
    {
        private readonly IHRRepository _hrRepository;
        private readonly IAuditService _audit;

        public HRService(IHRRepository hrRepository, IAuditService audit)
        {
            _hrRepository = hrRepository;
            _audit = audit;
        }

        #region Department

        public async Task<IEnumerable<Department>> GetAllDepartmentsAsync()
        {
            return await _hrRepository.GetAllDepartmentsAsync();
        } 
        public async Task<Department> GetDepartmentByIdAsync(int id)
        {
            return await _hrRepository.GetDepartmentByIdAsync(id);
        }
       
        public async Task<bool> CreateDepartmentAsync(Department department)
        {
            return await _hrRepository.CreateDepartmentAsync(department);
        }
        public async Task<bool> UpdateDepartmentAsync(Department department)
        {
            return await _hrRepository.UpdateDepartmentAsync(department);
        }
        public async Task<bool> DeleteDepartmentAsync(int id)
        {
            return await _hrRepository.DeleteDepartmentAsync(id);
        }

        #endregion

        #region Designation
        public async Task<IEnumerable<Designation>> GetAllDesignationsAsync()
        {
            return await _hrRepository.GetAllDesignationsAsync();
        }

        public async Task<Designation> GetDesignationByIdAsync(int id)
        {
            return await _hrRepository.GetDesignationByIdAsync(id);
        }

        public async Task<bool> CreateDesignationAsync(Designation model)
        {
            return await _hrRepository.CreateDesignationAsync(model);
        }

        public async Task<bool> UpdateDesignationAsync(Designation model)
        {
            return await _hrRepository.UpdateDesignationAsync(model);
        }

        public async Task<bool> DeleteDesignationAsync(int id)
        {
            return await _hrRepository.DeleteDesignationAsync(id);
        }

        #endregion

        #region employee

        // Locations
        //public Task<IEnumerable<Location>> GetAllLocationsAsync() => _hrRepository.GetAllLocationsAsync();
        //public Task<Location> GetLocationByIdAsync(int id) => _hrRepository.GetLocationByIdAsync(id);
        //public Task<bool> CreateLocationAsync(Location location) => Task.FromResult(false); // optional direct call to repo if needed
        //public Task<bool> UpdateLocationAsync(Location location) => Task.FromResult(false);
        //public Task<bool> DeleteLocationAsync(int id) => Task.FromResult(false);


        public async Task<IEnumerable<EmployeeFullModel>> GetAllEmployeesAsync()
        {
            return await _hrRepository.GetAllEmployeesAsync();
        }

        public async Task<EmployeeFullModel> GetEmployeeByIdAsync(int id)
        {
            return await _hrRepository.GetEmployeeByIdAsync(id);
        }

        public async Task<bool> CreateEmployeeFullAsync(EmployeeFullModel model)
        {
            await ValidateEmployeeAsync(model, 0);
            var ok = await _hrRepository.CreateEmployeeFullAsync(model);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "EmployeeCreated", "Employee", model.EmployeeCode,
                    $"Employee {model.EmployeeCode} {model.FirstName} {model.LastName} created", null, EmployeeAuditView(model));
            return ok;
        }

        public async Task<bool> UpdateEmployeeFullAsync(EmployeeFullModel model)
        {
            await ValidateEmployeeAsync(model, model.EmployeeID);
            var old = await _hrRepository.GetEmployeeByIdAsync(model.EmployeeID);
            var ok = await _hrRepository.UpdateEmployeeFullAsync(model);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "EmployeeUpdated", "Employee", model.EmployeeID,
                    $"Employee {model.EmployeeCode} {model.FirstName} {model.LastName} updated", EmployeeAuditView(old), EmployeeAuditView(model));
            return ok;
        }

        public async Task<bool> DeleteEmployeeAsync(int id)
        {
            var old = await _hrRepository.GetEmployeeByIdAsync(id);
            var ok = await _hrRepository.DeleteEmployeeAsync(id);
            if (ok)
                await _audit.LogAsync(AuditModules.HR, "EmployeeDeleted", "Employee", id,
                    $"Employee {old?.EmployeeCode} {old?.FirstName} {old?.LastName} deleted", EmployeeAuditView(old), null);
            return ok;
        }

        /// <summary>Employee code must be unique, names and dates must be sensible.</summary>
        private async Task ValidateEmployeeAsync(EmployeeFullModel model, int employeeId)
        {
            if (model == null) throw new InvalidOperationException("Employee data is missing.");
            if (string.IsNullOrWhiteSpace(model.FirstName))
                throw new InvalidOperationException("First name is required.");
            if (string.IsNullOrWhiteSpace(model.EmployeeCode))
                throw new InvalidOperationException("Employee code is required.");
            model.EmployeeCode = model.EmployeeCode.Trim();
            if (await _hrRepository.CountEmployeeCodeAsync(model.EmployeeCode, employeeId) > 0)
                throw new InvalidOperationException($"Employee code '{model.EmployeeCode}' is already used by another employee.");
            if (model.DateOfBirth.HasValue && model.DateOfBirth.Value.Date > DateTime.Today.AddYears(-14))
                throw new InvalidOperationException("Date of birth is not valid for an employee.");
            if (model.HireDate.HasValue && model.DateOfBirth.HasValue && model.HireDate.Value <= model.DateOfBirth.Value)
                throw new InvalidOperationException("Joining date must be after the date of birth.");
            if (model.HireDate.HasValue && model.HireDate.Value.Date > DateTime.Today.AddYears(1))
                throw new InvalidOperationException("Joining date is too far in the future.");
        }

        /// <summary>Fields written to the audit log for employee changes (documents are left out).</summary>
        private static object EmployeeAuditView(EmployeeFullModel e)
        {
            if (e == null) return null;
            return new
            {
                e.EmployeeID, e.EmployeeCode, e.FirstName, e.LastName, e.Gender, e.DateOfBirth, e.Email, e.Phone, e.HireDate,
                e.DepartmentID, e.DesignationID, e.LocationID, e.SupervisorID, e.IsActive, e.TerminationDate, e.TerminationReason
            };
        }   
        public async Task<IEnumerable<EmployeeDocument>> GetDocumentsByEmployeeIdAsync(int employeeId)
        {
            return await _hrRepository.GetDocumentsByEmployeeIdAsync(employeeId);
        }
        #endregion

        #region Job Posting
        // Job Posting
        public async Task<IEnumerable<JobPosting>> GetAllJobPostingsAsync() =>
            await _hrRepository.GetAllJobPostingsAsync();

        public async Task<JobPosting> GetJobPostingByIdAsync(int id) =>
            await _hrRepository.GetJobPostingByIdAsync(id);

        public async Task<bool> CreateJobPostingAsync(JobPosting job) =>
            await _hrRepository.CreateJobPostingAsync(job);

        public async Task<bool> UpdateJobPostingAsync(JobPosting job) =>
            await _hrRepository.UpdateJobPostingAsync(job);

        public async Task<bool> DeleteJobPostingAsync(int id) =>
            await _hrRepository.DeleteJobPostingAsync(id);

        #endregion

        #region Applicants
        // Applicants
        public async Task<IEnumerable<Applicant>> GetAllApplicantsAsync() =>
            await _hrRepository.GetAllApplicantsAsync();

        public async Task<Applicant> GetApplicantByIdAsync(int id) =>
            await _hrRepository.GetApplicantByIdAsync(id);

        public async Task<bool> CreateApplicantAsync(Applicant applicant) =>
            await _hrRepository.CreateApplicantAsync(applicant);

        public async Task<bool> UpdateApplicantAsync(Applicant applicant) =>
            await _hrRepository.UpdateApplicantAsync(applicant);

        public async Task<bool> DeleteApplicantAsync(int id) =>
            await _hrRepository.DeleteApplicantAsync(id);
        #endregion

        #region LeaveType
        public async Task<IEnumerable<LeaveType>> GetAllLeaveTypesAsync()
        {
            return await _hrRepository.GetAllLeaveTypesAsync();
        }

        public async Task<LeaveType> GetLeaveTypeByIdAsync(int id)
        {
            return await _hrRepository.GetLeaveTypeByIdAsync(id);
        }

        public async Task<bool> CreateLeaveTypeAsync(LeaveType leaveType)
        {
            return await _hrRepository.CreateLeaveTypeAsync(leaveType);
        }

        public async Task<bool> UpdateLeaveTypeAsync(LeaveType leaveType)
        {
            return await _hrRepository.UpdateLeaveTypeAsync(leaveType);
        }

        public async Task<bool> DeleteLeaveTypeAsync(int id)
        {
            return await _hrRepository.DeleteLeaveTypeAsync(id);
        }

        #endregion

        #region Holidays
        public async Task<IEnumerable<Holiday>> GetAllHolidaysAsync()
        {
            return await _hrRepository.GetAllHolidaysAsync();
        }

        public async Task<Holiday> GetHolidayByIdAsync(int id)
        {
            return await _hrRepository.GetHolidayByIdAsync(id);
        }

        public async Task<bool> CreateHolidayAsync(Holiday holiday)
        {
            return await _hrRepository.CreateHolidayAsync(holiday);
        }

        public async Task<bool> UpdateHolidayAsync(Holiday holiday)
        {
            return await _hrRepository.UpdateHolidayAsync(holiday);
        }

        public async Task<bool> DeleteHolidayAsync(int id)
        {
            return await _hrRepository.DeleteHolidayAsync(id);
        }

        #endregion

        #region Interviews

        public async Task<IEnumerable<Interview>> GetAllInterviewsAsync()
        {
            return await _hrRepository.GetAllInterviewsAsync();
        }

        public async Task<Interview> GetInterviewByIdAsync(int id)
        {
            return await _hrRepository.GetInterviewByIdAsync(id);
        }

        public async Task<bool> CreateInterviewAsync(Interview interview)
        {
            return await _hrRepository.CreateInterviewAsync(interview);
        }

        public async Task<bool> UpdateInterviewAsync(Interview interview)
        {
            return await _hrRepository.UpdateInterviewAsync(interview);
        }

        public async Task<bool> DeleteInterviewAsync(int id)
        {
            return await _hrRepository.DeleteInterviewAsync(id);
        }

        #endregion

        #region new payroll
        //public async Task<Employee> GetEmployeeByIdAsync(int id)
        //{
        //    return await _hrRepository.GetEmployeeByIdAsync(id);
        //}

        public async Task<IEnumerable<Employee>> GetActiveEmployeesAsync()
        {
            return await _hrRepository.GetActiveEmployeesAsync();
        }

        public async Task<IEnumerable<Employee>> GetEmployeesByIdsAsync(List<int> employeeIds)
        {
            return await _hrRepository.GetEmployeesByIdsAsync(employeeIds);
        }

        public async Task<IEnumerable<Employee>> GetEmployeesByDepartmentAsync(int departmentId)
        {
            return await _hrRepository.GetEmployeesByDepartmentAsync(departmentId);
        }

        public async Task<IEnumerable<Department>> GetDepartmentsAsync()
        {
            return await _hrRepository.GetDepartmentsAsync();
        }

        //public async Task<Department> GetDepartmentByIdAsync(int id)
        //{
        //    return await _hrRepository.GetDepartmentByIdAsync(id);
        //}

        public async Task<IEnumerable<Designation>> GetDesignationsAsync()
        {
            return await _hrRepository.GetDesignationsAsync();
        }
        #endregion
    }
}