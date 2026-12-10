using ERP.Web.Filters;
using ERP.Common.Security;
using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    [CustomAuthorize(ErpRoles.HRView)]
    [WriteAuthorize(ErpRoles.HRManage)]
    public partial class HRController : BaseController
    {
        private readonly ILog _logger;
        private readonly IHRService _hrSrvce;

        public HRController(IHRService hrRepo, ILog logger)
        {
            _hrSrvce = hrRepo;
            _logger = logger;
        }

        #region Department

        // GET: HR/GetDepartments
        [HttpGet]
        public async Task<JsonResult> GetDepartments()
        {
            try
            {
                var data = await _hrSrvce.GetAllDepartmentsAsync();
                return Json(new { success = true, data = data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetDepartments Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        // GET: HR/GetDepartment/5
        [HttpGet]
        public async Task<JsonResult> GetDepartment(int id)
        {
            try
            {
                var data = await _hrSrvce.GetDepartmentByIdAsync(id);

                if (data == null)
                    return Json(new { success = false, message = "Department not found" }, JsonRequestBehavior.AllowGet);

                return Json(new { success = true, data = data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetDepartment Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        // POST: HR/CreateDepartment
        [HttpPost]
        public async Task<JsonResult> CreateDepartment(Department model)
        {
            try
            {
                model.CreatedDate = DateTime.Now;

                bool result = await _hrSrvce.CreateDepartmentAsync(model);

                return Json(new
                {
                    success = result,
                    message = result ? "Department created successfully" : "Failed to create department"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateDepartment Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        // POST: HR/UpdateDepartment
        [HttpPost]
        public async Task<JsonResult> UpdateDepartment(Department model)
        {
            try
            {
                bool result = await _hrSrvce.UpdateDepartmentAsync(model);

                return Json(new
                {
                    success = result,
                    message = result ? "Department updated successfully" : "Failed to update department"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("UpdateDepartment Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        // POST: HR/DeleteDepartment/5
        [HttpPost]
        public async Task<JsonResult> DeleteDepartment(int id)
        {
            try
            {
                bool result = await _hrSrvce.DeleteDepartmentAsync(id);

                return Json(new
                {
                    success = result,
                    message = result ? "Department deleted successfully" : "Failed to delete department"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("DeleteDepartment Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Designation

        // GET: HR/GetDesignations
        [HttpGet]
        public async Task<JsonResult> GetDesignations()
        {
            try
            {
                var data = await _hrSrvce.GetAllDesignationsAsync();
                return Json(new { success = true, data = data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetDesignations Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        // GET: HR/GetDesignation/5
        [HttpGet]
        public async Task<JsonResult> GetDesignation(int id)
        {
            try
            {
                var data = await _hrSrvce.GetDesignationByIdAsync(id);

                if (data == null)
                    return Json(new { success = false, message = "Designation not found" }, JsonRequestBehavior.AllowGet);

                return Json(new { success = true, data = data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetDesignation Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        // POST: HR/CreateDesignation
        [HttpPost]
        public async Task<JsonResult> CreateDesignation(Designation model)
        {
            try
            {
                bool result = await _hrSrvce.CreateDesignationAsync(model);

                return Json(new
                {
                    success = result,
                    message = result ? "Designation created successfully" : "Failed to create designation"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateDesignation Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        // POST: HR/UpdateDesignation
        [HttpPost]
        public async Task<JsonResult> UpdateDesignation(Designation model)
        {
            try
            {
                bool result = await _hrSrvce.UpdateDesignationAsync(model);

                return Json(new
                {
                    success = result,
                    message = result ? "Designation updated successfully" : "Failed to update designation"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("UpdateDesignation Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        // POST: HR/DeleteDesignation
        [HttpPost]
        public async Task<JsonResult> DeleteDesignation(int id)
        {
            try
            {
                bool result = await _hrSrvce.DeleteDesignationAsync(id);

                return Json(new
                {
                    success = result,
                    message = result ? "Designation deleted successfully" : "Failed to delete designation"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("DeleteDesignation Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region employee


        [HttpGet]
        public async Task<JsonResult> GetEmployees()
        {
            try
            {
                var list = await _hrSrvce.GetAllEmployeesAsync();
                return Json(new { success = true, data = list }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetEmployees Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetEmployee(int id)
        {
            try
            {
                var emp = await _hrSrvce.GetEmployeeByIdAsync(id);
                if (emp == null) return Json(new { success = false, message = "Employee not found" }, JsonRequestBehavior.AllowGet);
                return Json(new { success = true, data = emp }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetEmployee Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        public ActionResult CreateEmployee()
        {
            return View();
        }


        //// Create employee: accepts EmployeeFullModel JSON (including Documents list)
        //[HttpPost]
        //public async Task<ActionResult> CreateEmployee(EmployeeFullModel model, HttpPostedFileBase DocumentFiles)
        //{
        //    try
        //    {
        //        var ok = await _hrSrvce.CreateEmployeeFullAsync(model);
        //        return Json(new { success = ok, message = ok ? "Employee created" : "Failed to create employee" });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error("CreateEmployee Error: ", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        [HttpPost]
        public async Task<JsonResult> CreateEmployee(EmployeeFullModel model, HttpPostedFileBase[] DocumentFiles)
        {
            try
            {
                // -------------- BASE FOLDER --------------------
                string baseFolder = Server.MapPath("~/Images/");
                if (!Directory.Exists(baseFolder))
                    Directory.CreateDirectory(baseFolder);

                // -------------- HR FOLDER -----------------------
                string hrFolder = Path.Combine(baseFolder, "HR");
                if (!Directory.Exists(hrFolder))
                    Directory.CreateDirectory(hrFolder);

                // -------------- EMPLOYEE FOLDER -----------------
                string employeeFolder = Path.Combine(hrFolder, "Employees");
                if (!Directory.Exists(employeeFolder))
                    Directory.CreateDirectory(employeeFolder);


                // -------------- SAVE MULTIPLE DOCUMENTS ----------
                if (DocumentFiles != null && DocumentFiles.Length > 0)
                {
                    foreach (var file in DocumentFiles)
                    {
                        if (file != null && file.ContentLength > 0)
                        {
                            string fileName = DateTime.Now.Ticks + "_" + Path.GetFileName(file.FileName);
                            string filePath = Path.Combine(employeeFolder, fileName);

                            // Save file
                            file.SaveAs(filePath);

                            // Add to Model.Documents
                            model.Documents.Add(new EmployeeDocument
                            {
                                DocumentName = fileName,
                                FilePath = "/Images/HR/Employees/" + fileName,   // relative path
                                UploadedDate = DateTime.Now
                            });
                        }
                    }
                }

                // ------ SAVE EMPLOYEE WITH DOCUMENTS TO DATABASE ------
                bool ok = await _hrSrvce.CreateEmployeeFullAsync(model);

                return Json(new { success = ok, message = ok ? "Employee created" : "Failed to create employee" });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateEmployee Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }


        // Update employee: accepts EmployeeFullModel JSON
        [HttpPost]
        public async Task<JsonResult> UpdateEmployee(EmployeeFullModel model, HttpPostedFileBase[] DocumentFiles)
        {
            try
            {
                // -------------- BASE FOLDER --------------------
                string baseFolder = Server.MapPath("~/Images/");
                if (!Directory.Exists(baseFolder))
                    Directory.CreateDirectory(baseFolder);

                string hrFolder = Path.Combine(baseFolder, "HR");
                if (!Directory.Exists(hrFolder))
                    Directory.CreateDirectory(hrFolder);

                string employeeFolder = Path.Combine(hrFolder, "Employees");
                if (!Directory.Exists(employeeFolder))
                    Directory.CreateDirectory(employeeFolder);

                // Ensure Documents list exists
                if (model.Documents == null)
                    model.Documents = new List<EmployeeDocument>();

                // -------------- SAVE NEW DOCUMENTS (if any) ----------
                if (DocumentFiles != null && DocumentFiles.Length > 0)
                {
                    foreach (var file in DocumentFiles)
                    {
                        if (file != null && file.ContentLength > 0)
                        {
                            string fileName = DateTime.Now.Ticks + "_" + Path.GetFileName(file.FileName);
                            string filePath = Path.Combine(employeeFolder, fileName);

                            file.SaveAs(filePath);

                            model.Documents.Add(new EmployeeDocument
                            {
                                DocumentName = fileName,
                                FilePath = "/Images/HR/Employees/" + fileName,
                                UploadedDate = DateTime.Now
                            });
                        }
                    }
                }

                // ------ UPDATE EMPLOYEE IN DATABASE ------
                bool ok = await _hrSrvce.UpdateEmployeeFullAsync(model);

                return Json(new { success = ok, message = ok ? "Employee updated" : "Failed to update employee" });
            }
            catch (Exception ex)
            {
                _logger.Error("UpdateEmployee Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) + " | " + ex.InnerException?.Message });
            }
        }

        // Delete employee
        [HttpPost]
        public async Task<JsonResult> DeleteEmployee(int id)
        {
            try
            {
                var ok = await _hrSrvce.DeleteEmployeeAsync(id);
                return Json(new { success = ok, message = ok ? "Employee deleted" : "Failed to delete employee" });
            }
            catch (Exception ex)
            {
                _logger.Error("DeleteEmployee Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        // ---------------- Documents (optional separate endpoints) ----------------

        // Get documents for employee
        [HttpGet]
        public async Task<JsonResult> GetEmployeeDocuments(int employeeId)
        {
            try
            {
                // call repo directly or through service — repo method exists
                var docs = await _hrSrvce.GetDocumentsByEmployeeIdAsync(employeeId)
                           ?? new List<EmployeeDocument>();
                return Json(new { success = true, data = docs }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetEmployeeDocuments Error: ", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        public ActionResult EmployeeEdit(int id)
        {
            ViewBag.EmployeeID = id;
            return View();
        }
        #endregion

        #region Job Postings


        // ------------------- Job Posting APIs ------------------------

        public async Task<JsonResult> GetJobPostings()
        {
            try
            {
                var data = await _hrSrvce.GetAllJobPostingsAsync();
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetJobPostings Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        public async Task<JsonResult> GetJobPosting(int id)
        {
            try
            {
                var data = await _hrSrvce.GetJobPostingByIdAsync(id);
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetJobPosting Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> CreateJobPosting(JobPosting job)
        {
            try
            {
                job.PostedDate = DateTime.Now;

                bool result = await _hrSrvce.CreateJobPostingAsync(job);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateJobPosting Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> UpdateJobPosting(JobPosting job)
        {
            try
            {
                bool result = await _hrSrvce.UpdateJobPostingAsync(job);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("UpdateJobPosting Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteJobPosting(int id)
        {
            try
            {
                bool result = await _hrSrvce.DeleteJobPostingAsync(id);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("DeleteJobPosting Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Applicants

        // --------------------- Applicants ---------------------------

        public async Task<JsonResult> GetApplicants()
        {
            try
            {
                var data = await _hrSrvce.GetAllApplicantsAsync();
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetApplicants Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        public async Task<JsonResult> GetApplicant(int id)
        {
            try
            {
                var applicant = await _hrSrvce.GetApplicantByIdAsync(id);

                if (applicant == null)
                {
                    return Json(new { success = false, message = "Applicant not found" },
                        JsonRequestBehavior.AllowGet);
                }

                // Build Full URL for File
                string fullFileUrl = string.Empty;

                if (!string.IsNullOrEmpty(applicant.ResumePath))
                {
                   
                    fullFileUrl = Request.Url.GetLeftPart(UriPartial.Authority) + applicant.ResumePath;
                }

                return Json(new
                {
                    success = true,
                    data = applicant,
                    fileUrl = fullFileUrl
                },
                JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("GetApplicant Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }


        [HttpPost]
        public async Task<JsonResult> CreateApplicant2(Applicant applicant)
        {
            try
            {
                bool result = await _hrSrvce.CreateApplicantAsync(applicant);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateApplicant Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        public ActionResult CreateApplicant()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> CreateApplicant(Applicant applicant, HttpPostedFileBase ResumeFile)
        {
            try
            {
                if (ResumeFile != null && ResumeFile.ContentLength > 0)
                {
                    // ----------- BASE FOLDER ----------
                    string baseFolder = Server.MapPath("~/Images/");
                    if (!Directory.Exists(baseFolder))
                        Directory.CreateDirectory(baseFolder);

                    // ----------- HR FOLDER ----------
                    string hrFolder = Path.Combine(baseFolder, "HR");
                    if (!Directory.Exists(hrFolder))
                        Directory.CreateDirectory(hrFolder);

                    // ----------- APPLICANTS FOLDER ----------
                    string applicantFolder = Path.Combine(hrFolder, "Applicants");
                    if (!Directory.Exists(applicantFolder))
                        Directory.CreateDirectory(applicantFolder);

                    // ----------- FILE SAVE ----------
                    string fileName = DateTime.Now.Ticks + "_" + Path.GetFileName(ResumeFile.FileName);
                    string filePath = Path.Combine(applicantFolder, fileName);

                    ResumeFile.SaveAs(filePath);

                    // Save DB Path (Relative Path)
                    applicant.ResumePath = "/Images/HR/Applicants/" + fileName;
                }
                else
                {
                    return Json(new { success = false, message = "Document file is required!" });
                }

                bool result = await _hrSrvce.CreateApplicantAsync(applicant);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("CreateApplicant Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        public ActionResult UpdateApplicant()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> UpdateApplicant(Applicant applicant, HttpPostedFileBase ResumeFile)
        {
            try
            {
                // Check: New File Upload?
                if (ResumeFile != null && ResumeFile.ContentLength > 0)
                {
                    // ----------- BASE FOLDER ----------
                    string baseFolder = Server.MapPath("~/Images/");
                    if (!Directory.Exists(baseFolder))
                        Directory.CreateDirectory(baseFolder);

                    // ----------- HR FOLDER ----------
                    string hrFolder = Path.Combine(baseFolder, "HR");
                    if (!Directory.Exists(hrFolder))
                        Directory.CreateDirectory(hrFolder);

                    // ----------- APPLICANTS FOLDER ----------
                    string applicantFolder = Path.Combine(hrFolder, "Applicants");
                    if (!Directory.Exists(applicantFolder))
                        Directory.CreateDirectory(applicantFolder);

                    // ----------- DELETE OLD FILE ----------
                    if (!string.IsNullOrEmpty(applicant.ResumePath))
                    {
                        string oldFilePath = Server.MapPath(applicant.ResumePath);
                        if (System.IO.File.Exists(oldFilePath))
                        {
                            System.IO.File.Delete(oldFilePath);
                        }
                    }

                    // ----------- SAVE NEW FILE ----------
                    string newFileName = DateTime.Now.Ticks + "_" + Path.GetFileName(ResumeFile.FileName);
                    string newFilePath = Path.Combine(applicantFolder, newFileName);

                    ResumeFile.SaveAs(newFilePath);

                    // Update DB Path
                    applicant.ResumePath = "/Images/HR/Applicants/" + newFileName;
                }
                // If no new file uploaded → keep existing applicant.ResumePath as-is

                bool result = await _hrSrvce.UpdateApplicantAsync(applicant);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("UpdateApplicant Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteApplicant(int id)
        {
            try
            {
                bool result = await _hrSrvce.DeleteApplicantAsync(id);
                return Json(new { success = result });
            }
            catch (Exception ex)
            {
                _logger.Error("DeleteApplicant Error", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region LeaveType

        // GET: /HR/LeaveTypes
        public async Task<ActionResult> LeaveTypes()
        {
            var result = await _hrSrvce.GetAllLeaveTypesAsync();
            return Json(result, JsonRequestBehavior.AllowGet);
        }

        // GET: /HR/LeaveTypeDetails/5
        public async Task<ActionResult> LeaveTypeDetails(int id)
        {
            try
            {
                var leaveType = await _hrSrvce.GetLeaveTypeByIdAsync(id);
                return Json(leaveType, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching LeaveType details", ex);
                return Json(null, JsonRequestBehavior.AllowGet);
            }
        }

        // POST: /HR/CreateLeaveType
        [HttpPost]
        public async Task<ActionResult> CreateLeaveType(LeaveType leaveType)
        {
            try
            {
                bool success = await _hrSrvce.CreateLeaveTypeAsync(leaveType);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating LeaveType", ex);
                return Json(new { success = false });
            }
        }

        // POST: /HR/UpdateLeaveType
        [HttpPost]
        public async Task<ActionResult> UpdateLeaveType(LeaveType leaveType)
        {
            try
            {
                bool success = await _hrSrvce.UpdateLeaveTypeAsync(leaveType);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating LeaveType", ex);
                return Json(new { success = false });
            }
        }

        // POST: /HR/DeleteLeaveType/5
        [HttpPost]
        public async Task<ActionResult> DeleteLeaveType(int id)
        {
            try
            {
                bool success = await _hrSrvce.DeleteLeaveTypeAsync(id);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting LeaveType", ex);
                return Json(new { success = false });
            }
        }

        #endregion

        #region Holidays

        // GET: /HR/Holidays
        public async Task<ActionResult> Holidays()
        {
            var result = await _hrSrvce.GetAllHolidaysAsync();
            return Json(result, JsonRequestBehavior.AllowGet);
        }

        // GET: /HR/HolidayDetails/5
        public async Task<ActionResult> HolidayDetails(int id)
        {
            try
            {
                var holiday = await _hrSrvce.GetHolidayByIdAsync(id);
                return Json(holiday, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching holiday details", ex);
                return Json(null, JsonRequestBehavior.AllowGet);
            }
        }

        // POST: /HR/CreateHoliday
        [HttpPost]
        public async Task<ActionResult> CreateHoliday(Holiday holiday)
        {
            try
            {
                bool success = await _hrSrvce.CreateHolidayAsync(holiday);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating holiday", ex);
                return Json(new { success = false });
            }
        }

        // POST: /HR/UpdateHoliday
        [HttpPost]
        public async Task<ActionResult> UpdateHoliday(Holiday holiday)
        {
            try
            {
                bool success = await _hrSrvce.UpdateHolidayAsync(holiday);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating holiday", ex);
                return Json(new { success = false });
            }
        }

        // POST: /HR/DeleteHoliday/5
        [HttpPost]
        public async Task<ActionResult> DeleteHoliday(int id)
        {
            try
            {
                bool success = await _hrSrvce.DeleteHolidayAsync(id);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting holiday", ex);
                return Json(new { success = false });
            }
        }

        #endregion

        #region Interviews

        // GET: HR/Interviews
        public async Task<ActionResult> Interviews()
        {
            var data = await _hrSrvce.GetAllInterviewsAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        // GET: HR/InterviewDetails/5
        public async Task<ActionResult> InterviewDetails(int id)
        {
            try
            {
                var result = await _hrSrvce.GetInterviewByIdAsync(id);
                return Json(result, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Interview details load failed", ex);
                return Json(null, JsonRequestBehavior.AllowGet);
            }
        }

        // POST: HR/CreateInterview
        [HttpPost]
        public async Task<ActionResult> CreateInterview(Interview interview)
        {
            try
            {
                bool success = await _hrSrvce.CreateInterviewAsync(interview);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating interview", ex);
                return Json(new { success = false });
            }
        }

        // POST: HR/UpdateInterview
        [HttpPost]
        public async Task<ActionResult> UpdateInterview(Interview interview)
        {
            try
            {
                bool success = await _hrSrvce.UpdateInterviewAsync(interview);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating interview", ex);
                return Json(new { success = false });
            }
        }

        // POST: HR/DeleteInterview/5
        [HttpPost]
        public async Task<ActionResult> DeleteInterview(int id)
        {
            try
            {
                bool success = await _hrSrvce.DeleteInterviewAsync(id);
                return Json(new { success });
            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting interview", ex);
                return Json(new { success = false });
            }
        }

        #endregion

        // ============ EDIT ACTIONS (VIEWS) ============

        public ActionResult DepartmentEdit(int id)
        {
            ViewBag.DepartmentID = id;
            return View();
        }

        public ActionResult DesignationEdit(int id)
        {
            ViewBag.DesignationID = id;
            return View();
        }

        public ActionResult JobPostingsEdit(int id)
        {
            ViewBag.JobID = id;
            return View();
        }
        public ActionResult Index()
        {
            return View();
        }

        public  ActionResult EmployeeList()
        {
            return View();
        }

        public ActionResult EmployeeCreate()
        {
            return View();
        }

        public ActionResult EmployeeDelete()
        {
            return View();
        }




        public ActionResult DesignationList()
        {
            return View();
        }

        public ActionResult DesignationCreate()
        {
            return View();
        }

        public ActionResult DesignationDelete()
        {
            return View();
        }





        public ActionResult DepartmentList()
        {
            return View();
        }

        public ActionResult DepartmentCreate()
        {
            return View();
        }

        public ActionResult DepartmentDelete()
        {
            return View();
        }




        public ActionResult JobPostingsList()
        {
            return View();
        }

        public ActionResult JobPostingsCreate()
        {
            return View();
        }

        public ActionResult JobPostingsDelete()
        {
            return View();
        }




        public ActionResult ApplicantList()
        {
            return View();
        }

        public ActionResult ApplicantCreate()
        {
            return View();
        }

        public ActionResult ApplicantDelete()
        {
            return View();
        }



        // Attendance() is implemented in HRController.LeaveAttendance.cs
        public ActionResult LeaveManagement()
        {
            return RedirectToAction("LeaveRequestList");
        }

        public ActionResult EmployeeSalary()
        {
            return View();
        }
        // ============ LEAVE TYPE VIEWS ============
        public ActionResult LeaveTypeList() { return View(); }
        public ActionResult LeaveTypeCreate() { return View(); }
        public ActionResult LeaveTypeEdit(int id) { ViewBag.LeaveTypeID = id; return View(); }

        // ============ HOLIDAY VIEWS ============
        public ActionResult HolidayList() { return View(); }
        public ActionResult HolidayCreate() { return View(); }
        public ActionResult HolidayEdit(int id) { ViewBag.HolidayID = id; return View(); }

        // ============ INTERVIEW VIEWS ============
        public ActionResult InterviewList() { return View(); }
        public ActionResult InterviewCreate() { return View(); }
        public ActionResult InterviewEdit(int id) { ViewBag.InterviewID = id; return View(); }
    }
}