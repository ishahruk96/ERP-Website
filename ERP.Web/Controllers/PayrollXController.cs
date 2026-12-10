using ERP.Common.Models;
using ERP.Common.ViewModels;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    public class PayrollXController : BaseController
    {
        private readonly IPayrollXService _payrollService;
        private readonly IHRService _hrService;

        public PayrollXController(IPayrollXService payrollService, IHRService hrService, ILog logger)
        {
            _payrollService = payrollService;
            _hrService = hrService;
            _logger = logger;
        }

        #region Dashboard

        /// <summary>
        /// Legacy placeholder page ("XXXXX"). PayrollX is an older copy of the payroll module that predates the
        /// review / approval workflow, segregation of duties and journal posting; it is not linked from any menu.
        /// The URL now opens the real payroll module instead of the empty placeholder.
        /// </summary>
        public ActionResult Index()
        {
            return RedirectToAction("Index", "Payroll");
        }

        #endregion

    }
}