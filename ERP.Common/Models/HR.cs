using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
   
        // ========== HR SCHEMA ==========

        [Table("HR.Departments")]
        public class Department
        {
            public int DepartmentID { get; set; }
            public string DepartmentName { get; set; }
            public string Description { get; set; }
            public bool IsActive { get; set; }
            public DateTime CreatedDate { get; set; }
        }

        [Table("HR.Designations")]
        public class Designation
        {
            public int DesignationID { get; set; }
            public string DesignationName { get; set; }
            public int DepartmentID { get; set; }
            public bool IsActive { get; set; }

            public string DepartmentName { get; set; }
        }

        [Table("HR.Locations")]
        public class Location
        {
            public int LocationID { get; set; }
            public string LocationName { get; set; }
            public string Address { get; set; }
            public string City { get; set; }
            public string Country { get; set; }
        }

        [Table("HR.Employees")]
        public class Employee
        {
            public int EmployeeID { get; set; }
            public string EmployeeCode { get; set; }
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public string Gender { get; set; }
            public DateTime? DateOfBirth { get; set; }
            public string Email { get; set; }
            public string Phone { get; set; }
            public DateTime? HireDate { get; set; }
            public int DepartmentID { get; set; }
            public int DesignationID { get; set; }
            public int LocationID { get; set; }
            public int? SupervisorID { get; set; }
            public Guid? UserId { get; set; }
            public bool IsActive { get; set; }
            public DateTime CreatedDate { get; set; }

            // Added by script 04: last working day. Payroll excludes / prorates employees by Hire- and TerminationDate.
            public DateTime? TerminationDate { get; set; }
            public string TerminationReason { get; set; }

            // Navigation Properties
            [ForeignKey("DepartmentID")]
            public virtual Department Department { get; set; }

            [ForeignKey("DesignationID")]
            public virtual Designation Designation { get; set; }

            [ForeignKey("LocationID")]
            public virtual Location Location { get; set; }

            // Extended properties (not mapped to database)
            [NotMapped]
            public string DepartmentName { get; set; }

            [NotMapped]
            public string DesignationName { get; set; }

            [NotMapped]
            public string LocationName { get; set; }

        }

        [Table("HR.EmployeeDocuments")]
        public class EmployeeDocument
        {
            public int DocumentID { get; set; }
            public int EmployeeID { get; set; }
            public string DocumentName { get; set; }
            public string FilePath { get; set; }
            public DateTime UploadedDate { get; set; }
        }

        [Table("HR.LeaveTypes")]
        public class LeaveType
        {
            public int LeaveTypeID { get; set; }
            public string LeaveTypeName { get; set; }
            public int MaxDaysPerYear { get; set; }
            public bool IsPaid { get; set; }
        }

        [Table("HR.LeaveRequests")]
        public class LeaveRequest
        {
            public int LeaveRequestID { get; set; }
            public int EmployeeID { get; set; }
            public int LeaveTypeID { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public string Reason { get; set; }
            public string Status { get; set; }       // Pending | Approved | Rejected | Cancelled
            public int? ApprovedBy { get; set; }      // approver EmployeeID (if the user is an employee)
            public DateTime RequestedDate { get; set; }

            // Added by script 02
            public decimal? TotalDays { get; set; }
            public DateTime? ApprovedOn { get; set; }
            public string ApproverRemarks { get; set; }
            public Guid? ApprovedByUser { get; set; }

            // display
            public string EmployeeName { get; set; }
            public string EmployeeCode { get; set; }
            public string LeaveTypeName { get; set; }
            public bool IsPaid { get; set; }
        }

        /// <summary>Leave entitlement / usage of one employee for one leave type in a year.</summary>
        public class LeaveBalance
        {
            public int LeaveTypeID { get; set; }
            public string LeaveTypeName { get; set; }
            public bool IsPaid { get; set; }
            public int MaxDaysPerYear { get; set; }
            public decimal UsedDays { get; set; }
            public decimal PendingDays { get; set; }
            public decimal RemainingDays { get { return MaxDaysPerYear <= 0 ? 0 : MaxDaysPerYear - UsedDays - PendingDays; } }
        }

        [Table("HR.Attendance")]
        public class Attendance
        {
            public int AttendanceID { get; set; }
            public int EmployeeID { get; set; }
            public DateTime AttendanceDate { get; set; }
            public DateTime? CheckInTime { get; set; }
            public DateTime? CheckOutTime { get; set; }
            public string Status { get; set; }        // Present | Absent | Late | HalfDay | Leave | Holiday

            // Added by script 02
            public string Remarks { get; set; }
            public decimal? WorkHours { get; set; }

            // Added by script 04: where the record came from and who corrected it last
            public string Source { get; set; }          // Manual | Device | Import | Correction
            public Guid? UpdatedBy { get; set; }
            public DateTime? UpdatedDate { get; set; }

            // display
            public string EmployeeName { get; set; }
            public string EmployeeCode { get; set; }
            public string DepartmentName { get; set; }
        }

        /// <summary>Per-employee attendance counts for a date range.</summary>
        public class AttendanceSummary
        {
            public int EmployeeID { get; set; }
            public string EmployeeName { get; set; }
            public string EmployeeCode { get; set; }
            public int PresentDays { get; set; }
            public int LateDays { get; set; }
            public int HalfDays { get; set; }
            public int AbsentDays { get; set; }
            public int LeaveDays { get; set; }
            public decimal TotalWorkHours { get; set; }
        }

        [Table("HR.Holidays")]
        public class Holiday
        {
            public int HolidayID { get; set; }
            public string HolidayName { get; set; }
            public DateTime HolidayDate { get; set; }
            public string Description { get; set; }
        }

        [Table("HR.JobPostings")]
        public class JobPosting
        {
            public int JobID { get; set; }
            public string Title { get; set; }
            public int DepartmentID { get; set; }
            public string Description { get; set; }
            public DateTime PostedDate { get; set; }
            public DateTime ExpiredDate { get; set; }
            public string Status { get; set; }


            public string DepartmentName { get; set; }
        }

        [Table("HR.Applicants")]
        public class Applicant
        {
            public int ApplicantID { get; set; }
            public int JobID { get; set; }
            public string ApplicantName { get; set; }
            public string Email { get; set; }
            public string Phone { get; set; }
            public string ResumePath { get; set; }
            public string Status { get; set; }

            public string JobTitle { get; set; }

        }

        [Table("HR.Interviews")]
        public class Interview
        {
            public int InterviewID { get; set; }
            public int ApplicantID { get; set; }
            public DateTime ScheduledDate { get; set; }
            public int InterviewerID { get; set; }
            public string Remarks { get; set; }
            public string Result { get; set; }

            public string ApplicantName { get; set; }
            public string InterviewerName { get; set; }


        }

        [Table("HR.KPIs")]
        public class KPI
        {
            public int KpiID { get; set; }
            public int EmployeeID { get; set; }
            public string KpiName { get; set; }
            public decimal TargetValue { get; set; }
            public decimal AchievedValue { get; set; }
            public DateTime EvaluationDate { get; set; }
        }

        [Table("HR.Appraisals")]
        public class Appraisal
        {
            public int AppraisalID { get; set; }
            public int EmployeeID { get; set; }
            public int ReviewerID { get; set; }
            public DateTime ReviewDate { get; set; }
            public string Comments { get; set; }
            public int Rating { get; set; }
        }


}
