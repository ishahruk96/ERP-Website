// ERP.Web/Controllers/Api/HRApiController.cs
using ERP.Web.Filters;
using ERP.Common.Security;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Mvc;
using ERP.Common.Models;
using ERP.Service.Interfaces;
using ERP.Web.Controllers.Api;
using ERP.Web.Handlers;
using log4net;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/hr")]
    [JwtAuthenticationWrite(ErpRoles.HRView, ErpRoles.HRManage)]
    public class HRApiController : BaseApiController
    {
        private readonly IHRService _hrService;

        public HRApiController()
        {
            _hrService = Mvc.DependencyResolver.Current.GetService<IHRService>();
        }

        public HRApiController(IHRService hrService, ILog logger)
            : base()
        {
            _hrService = hrService;
            _logger = logger;
        }

        #region Department APIs

        [Http.HttpGet]
        [Http.Route("departments")]
        public async Task<IHttpActionResult> GetDepartments()
        {
            try
            {
                var departments = await _hrService.GetAllDepartmentsAsync();
                return SuccessResponse(departments, "Departments retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching departments", ex);
                return ErrorResponse(ex, "Failed to retrieve departments");
            }
        }

        [Http.HttpGet]
        [Http.Route("departments/{id:int}")]
        public async Task<IHttpActionResult> GetDepartment(int id)
        {
            try
            {
                var department = await _hrService.GetDepartmentByIdAsync(id);
                if (department == null)
                    return NotFoundResponse("Department not found");

                return SuccessResponse(department, "Department retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching department {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve department");
            }
        }

        [Http.HttpPost]
        [Http.Route("departments")]
        public async Task<IHttpActionResult> CreateDepartment([Http.FromBody] Department model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedDate = DateTime.Now;
                var result = await _hrService.CreateDepartmentAsync(model);

                return SuccessResponse(new { Success = result }, result ? "Department created successfully" : "Failed to create department");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating department", ex);
                return ErrorResponse(ex, "Failed to create department");
            }
        }

        [Http.HttpPut]
        [Http.Route("departments/{id:int}")]
        public async Task<IHttpActionResult> UpdateDepartment(int id, [Http.FromBody] Department model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateDepartmentAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Department updated successfully" : "Failed to update department");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating department {id}", ex);
                return ErrorResponse(ex, "Failed to update department");
            }
        }

        [Http.HttpDelete]
        [Http.Route("departments/{id:int}")]
        public async Task<IHttpActionResult> DeleteDepartment(int id)
        {
            try
            {
                var result = await _hrService.DeleteDepartmentAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Department deleted successfully" : "Failed to delete department");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting department {id}", ex);
                return ErrorResponse(ex, "Failed to delete department");
            }
        }

        #endregion

        #region Designation APIs

        [Http.HttpGet]
        [Http.Route("designations")]
        public async Task<IHttpActionResult> GetDesignations()
        {
            try
            {
                var designations = await _hrService.GetAllDesignationsAsync();
                return SuccessResponse(designations, "Designations retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching designations", ex);
                return ErrorResponse(ex, "Failed to retrieve designations");
            }
        }

        [Http.HttpGet]
        [Http.Route("designations/{id:int}")]
        public async Task<IHttpActionResult> GetDesignation(int id)
        {
            try
            {
                var designation = await _hrService.GetDesignationByIdAsync(id);
                if (designation == null)
                    return NotFoundResponse("Designation not found");

                return SuccessResponse(designation, "Designation retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching designation {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve designation");
            }
        }

        [Http.HttpPost]
        [Http.Route("designations")]
        public async Task<IHttpActionResult> CreateDesignation([Http.FromBody] Designation model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateDesignationAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Designation created successfully" : "Failed to create designation");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating designation", ex);
                return ErrorResponse(ex, "Failed to create designation");
            }
        }

        [Http.HttpPut]
        [Http.Route("designations/{id:int}")]
        public async Task<IHttpActionResult> UpdateDesignation(int id, [Http.FromBody] Designation model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateDesignationAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Designation updated successfully" : "Failed to update designation");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating designation {id}", ex);
                return ErrorResponse(ex, "Failed to update designation");
            }
        }

        [Http.HttpDelete]
        [Http.Route("designations/{id:int}")]
        public async Task<IHttpActionResult> DeleteDesignation(int id)
        {
            try
            {
                var result = await _hrService.DeleteDesignationAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Designation deleted successfully" : "Failed to delete designation");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting designation {id}", ex);
                return ErrorResponse(ex, "Failed to delete designation");
            }
        }

        #endregion

        #region Employee APIs

        [Http.HttpGet]
        [Http.Route("employees")]
        public async Task<IHttpActionResult> GetEmployees()
        {
            try
            {
                var employees = await _hrService.GetAllEmployeesAsync();
                return SuccessResponse(employees, "Employees retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching employees", ex);
                return ErrorResponse(ex, "Failed to retrieve employees");
            }
        }

        [Http.HttpGet]
        [Http.Route("employees/{id:int}")]
        public async Task<IHttpActionResult> GetEmployee(int id)
        {
            try
            {
                var employee = await _hrService.GetEmployeeByIdAsync(id);
                if (employee == null)
                    return NotFoundResponse("Employee not found");

                return SuccessResponse(employee, "Employee retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching employee {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve employee");
            }
        }

        [Http.HttpPost]
        [Http.Route("employees")]
        public async Task<IHttpActionResult> CreateEmployee([Http.FromBody] EmployeeFullModel model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateEmployeeFullAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Employee created successfully" : "Failed to create employee");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating employee", ex);
                return ErrorResponse(ex, "Failed to create employee");
            }
        }

        [Http.HttpPut]
        [Http.Route("employees/{id:int}")]
        public async Task<IHttpActionResult> UpdateEmployee(int id, [Http.FromBody] EmployeeFullModel model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateEmployeeFullAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Employee updated successfully" : "Failed to update employee");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating employee {id}", ex);
                return ErrorResponse(ex, "Failed to update employee");
            }
        }

        [Http.HttpDelete]
        [Http.Route("employees/{id:int}")]
        public async Task<IHttpActionResult> DeleteEmployee(int id)
        {
            try
            {
                var result = await _hrService.DeleteEmployeeAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Employee deleted successfully" : "Failed to delete employee");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting employee {id}", ex);
                return ErrorResponse(ex, "Failed to delete employee");
            }
        }

        [Http.HttpGet]
        [Http.Route("employees/{employeeId:int}/documents")]
        public async Task<IHttpActionResult> GetEmployeeDocuments(int employeeId)
        {
            try
            {
                var docs = await _hrService.GetDocumentsByEmployeeIdAsync(employeeId);
                return SuccessResponse(docs ?? new List<EmployeeDocument>(), "Employee documents retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching documents for employee {employeeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve employee documents");
            }
        }

        #endregion

        #region Job Posting APIs

        [Http.HttpGet]
        [Http.Route("job-postings")]
        public async Task<IHttpActionResult> GetJobPostings()
        {
            try
            {
                var postings = await _hrService.GetAllJobPostingsAsync();
                return SuccessResponse(postings, "Job postings retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching job postings", ex);
                return ErrorResponse(ex, "Failed to retrieve job postings");
            }
        }

        [Http.HttpGet]
        [Http.Route("job-postings/{id:int}")]
        public async Task<IHttpActionResult> GetJobPosting(int id)
        {
            try
            {
                var posting = await _hrService.GetJobPostingByIdAsync(id);
                if (posting == null)
                    return NotFoundResponse("Job posting not found");

                return SuccessResponse(posting, "Job posting retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching job posting {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve job posting");
            }
        }

        [Http.HttpPost]
        [Http.Route("job-postings")]
        public async Task<IHttpActionResult> CreateJobPosting([Http.FromBody] JobPosting model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.PostedDate = DateTime.Now;
                var result = await _hrService.CreateJobPostingAsync(model);

                return SuccessResponse(new { Success = result }, result ? "Job posting created successfully" : "Failed to create job posting");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating job posting", ex);
                return ErrorResponse(ex, "Failed to create job posting");
            }
        }

        [Http.HttpPut]
        [Http.Route("job-postings/{id:int}")]
        public async Task<IHttpActionResult> UpdateJobPosting(int id, [Http.FromBody] JobPosting model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateJobPostingAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Job posting updated successfully" : "Failed to update job posting");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating job posting {id}", ex);
                return ErrorResponse(ex, "Failed to update job posting");
            }
        }

        [Http.HttpDelete]
        [Http.Route("job-postings/{id:int}")]
        public async Task<IHttpActionResult> DeleteJobPosting(int id)
        {
            try
            {
                var result = await _hrService.DeleteJobPostingAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Job posting deleted successfully" : "Failed to delete job posting");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting job posting {id}", ex);
                return ErrorResponse(ex, "Failed to delete job posting");
            }
        }

        #endregion

        #region Applicant APIs

        [Http.HttpGet]
        [Http.Route("applicants")]
        public async Task<IHttpActionResult> GetApplicants()
        {
            try
            {
                var applicants = await _hrService.GetAllApplicantsAsync();
                return SuccessResponse(applicants, "Applicants retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching applicants", ex);
                return ErrorResponse(ex, "Failed to retrieve applicants");
            }
        }

        [Http.HttpGet]
        [Http.Route("applicants/{id:int}")]
        public async Task<IHttpActionResult> GetApplicant(int id)
        {
            try
            {
                var applicant = await _hrService.GetApplicantByIdAsync(id);
                if (applicant == null)
                    return NotFoundResponse("Applicant not found");

                return SuccessResponse(applicant, "Applicant retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching applicant {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve applicant");
            }
        }

        [Http.HttpPost]
        [Http.Route("applicants")]
        public async Task<IHttpActionResult> CreateApplicant([Http.FromBody] Applicant model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateApplicantAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Applicant created successfully" : "Failed to create applicant");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating applicant", ex);
                return ErrorResponse(ex, "Failed to create applicant");
            }
        }

        [Http.HttpPut]
        [Http.Route("applicants/{id:int}")]
        public async Task<IHttpActionResult> UpdateApplicant(int id, [Http.FromBody] Applicant model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateApplicantAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Applicant updated successfully" : "Failed to update applicant");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating applicant {id}", ex);
                return ErrorResponse(ex, "Failed to update applicant");
            }
        }

        [Http.HttpDelete]
        [Http.Route("applicants/{id:int}")]
        public async Task<IHttpActionResult> DeleteApplicant(int id)
        {
            try
            {
                var result = await _hrService.DeleteApplicantAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Applicant deleted successfully" : "Failed to delete applicant");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting applicant {id}", ex);
                return ErrorResponse(ex, "Failed to delete applicant");
            }
        }

        #endregion

        #region Leave Type APIs

        [Http.HttpGet]
        [Http.Route("leave-types")]
        public async Task<IHttpActionResult> GetLeaveTypes()
        {
            try
            {
                var leaveTypes = await _hrService.GetAllLeaveTypesAsync();
                return SuccessResponse(leaveTypes, "Leave types retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching leave types", ex);
                return ErrorResponse(ex, "Failed to retrieve leave types");
            }
        }

        [Http.HttpGet]
        [Http.Route("leave-types/{id:int}")]
        public async Task<IHttpActionResult> GetLeaveType(int id)
        {
            try
            {
                var leaveType = await _hrService.GetLeaveTypeByIdAsync(id);
                if (leaveType == null)
                    return NotFoundResponse("Leave type not found");

                return SuccessResponse(leaveType, "Leave type retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching leave type {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve leave type");
            }
        }

        [Http.HttpPost]
        [Http.Route("leave-types")]
        public async Task<IHttpActionResult> CreateLeaveType([Http.FromBody] LeaveType model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateLeaveTypeAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Leave type created successfully" : "Failed to create leave type");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating leave type", ex);
                return ErrorResponse(ex, "Failed to create leave type");
            }
        }

        [Http.HttpPut]
        [Http.Route("leave-types/{id:int}")]
        public async Task<IHttpActionResult> UpdateLeaveType(int id, [Http.FromBody] LeaveType model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateLeaveTypeAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Leave type updated successfully" : "Failed to update leave type");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating leave type {id}", ex);
                return ErrorResponse(ex, "Failed to update leave type");
            }
        }

        [Http.HttpDelete]
        [Http.Route("leave-types/{id:int}")]
        public async Task<IHttpActionResult> DeleteLeaveType(int id)
        {
            try
            {
                var result = await _hrService.DeleteLeaveTypeAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Leave type deleted successfully" : "Failed to delete leave type");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting leave type {id}", ex);
                return ErrorResponse(ex, "Failed to delete leave type");
            }
        }

        #endregion

        #region Holiday APIs

        [Http.HttpGet]
        [Http.Route("holidays")]
        public async Task<IHttpActionResult> GetHolidays()
        {
            try
            {
                var holidays = await _hrService.GetAllHolidaysAsync();
                return SuccessResponse(holidays, "Holidays retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching holidays", ex);
                return ErrorResponse(ex, "Failed to retrieve holidays");
            }
        }

        [Http.HttpGet]
        [Http.Route("holidays/{id:int}")]
        public async Task<IHttpActionResult> GetHoliday(int id)
        {
            try
            {
                var holiday = await _hrService.GetHolidayByIdAsync(id);
                if (holiday == null)
                    return NotFoundResponse("Holiday not found");

                return SuccessResponse(holiday, "Holiday retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching holiday {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve holiday");
            }
        }

        [Http.HttpPost]
        [Http.Route("holidays")]
        public async Task<IHttpActionResult> CreateHoliday([Http.FromBody] Holiday model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateHolidayAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Holiday created successfully" : "Failed to create holiday");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating holiday", ex);
                return ErrorResponse(ex, "Failed to create holiday");
            }
        }

        [Http.HttpPut]
        [Http.Route("holidays/{id:int}")]
        public async Task<IHttpActionResult> UpdateHoliday(int id, [Http.FromBody] Holiday model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateHolidayAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Holiday updated successfully" : "Failed to update holiday");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating holiday {id}", ex);
                return ErrorResponse(ex, "Failed to update holiday");
            }
        }

        [Http.HttpDelete]
        [Http.Route("holidays/{id:int}")]
        public async Task<IHttpActionResult> DeleteHoliday(int id)
        {
            try
            {
                var result = await _hrService.DeleteHolidayAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Holiday deleted successfully" : "Failed to delete holiday");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting holiday {id}", ex);
                return ErrorResponse(ex, "Failed to delete holiday");
            }
        }

        #endregion

        #region Interview APIs

        [Http.HttpGet]
        [Http.Route("interviews")]
        public async Task<IHttpActionResult> GetInterviews()
        {
            try
            {
                var interviews = await _hrService.GetAllInterviewsAsync();
                return SuccessResponse(interviews, "Interviews retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching interviews", ex);
                return ErrorResponse(ex, "Failed to retrieve interviews");
            }
        }

        [Http.HttpGet]
        [Http.Route("interviews/{id:int}")]
        public async Task<IHttpActionResult> GetInterview(int id)
        {
            try
            {
                var interview = await _hrService.GetInterviewByIdAsync(id);
                if (interview == null)
                    return NotFoundResponse("Interview not found");

                return SuccessResponse(interview, "Interview retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching interview {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve interview");
            }
        }

        [Http.HttpPost]
        [Http.Route("interviews")]
        public async Task<IHttpActionResult> CreateInterview([Http.FromBody] Interview model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.CreateInterviewAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Interview created successfully" : "Failed to create interview");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating interview", ex);
                return ErrorResponse(ex, "Failed to create interview");
            }
        }

        [Http.HttpPut]
        [Http.Route("interviews/{id:int}")]
        public async Task<IHttpActionResult> UpdateInterview(int id, [Http.FromBody] Interview model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var result = await _hrService.UpdateInterviewAsync(model);
                return SuccessResponse(new { Success = result }, result ? "Interview updated successfully" : "Failed to update interview");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating interview {id}", ex);
                return ErrorResponse(ex, "Failed to update interview");
            }
        }

        [Http.HttpDelete]
        [Http.Route("interviews/{id:int}")]
        public async Task<IHttpActionResult> DeleteInterview(int id)
        {
            try
            {
                var result = await _hrService.DeleteInterviewAsync(id);
                return SuccessResponse(new { Success = result }, result ? "Interview deleted successfully" : "Failed to delete interview");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting interview {id}", ex);
                return ErrorResponse(ex, "Failed to delete interview");
            }
        }

        #endregion
    }
}