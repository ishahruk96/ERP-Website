using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
    public class EmployeeFullModel
    {
        //  Employee Table Fields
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
        public DateTime? TerminationDate { get; set; }
        public string TerminationReason { get; set; }

        //  Department Table Fields (Join)
        public string DepartmentName { get; set; }

        //  Designation Table Fields (Join)
        public string DesignationName { get; set; }

        //  Location Table Fields (Join)
        public string LocationName { get; set; }
        public string Address { get; set; }
        public string City { get; set; }
        public string Country { get; set; }

        //  Documents (Multiple)
        public List<EmployeeDocument> Documents { get; set; } = new List<EmployeeDocument>();
    }

}
