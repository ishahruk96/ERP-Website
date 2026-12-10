using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Common.Models
{
   

        // ========== PAYROLL SCHEMA ==========

        [Table("Payroll.SalarySetup")]
        public class SalarySetup
        {
            public int SalarySetupID { get; set; }
            public int EmployeeID { get; set; }
            public decimal BasicSalary { get; set; }
            public decimal Allowances { get; set; }
            public decimal Deductions { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveTo { get; set; }
        }

        [Table("Payroll.Payslips")]
        public class Payslip
        {
            public int PayslipID { get; set; }
            public int EmployeeID { get; set; }
            public int Month { get; set; }
            public int Year { get; set; }
            public decimal GrossSalary { get; set; }
            public decimal NetSalary { get; set; }
            public DateTime GeneratedDate { get; set; }
        }

        [Table("Payroll.TaxBenefits")]
        public class TaxBenefit
        {
            public int TaxBenefitID { get; set; }
            public int EmployeeID { get; set; }
            public string BenefitType { get; set; }
            public decimal Amount { get; set; }
        }
    

}
