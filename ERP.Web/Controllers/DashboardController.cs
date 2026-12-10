// ERP.Web/Controllers/DashboardController.cs
using ERP.Common.Models.ViewModels;
using ERP.Service.Interfaces;
using ERP.Web.Filters;
using log4net;
using System;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Main (landing) dashboard across Accounting, Sales, HR and Payroll.
    /// All figures come from one aggregated call (IDashboardService) so the page loads with a single request.
    /// </summary>
    [CustomAuthorize]
    public class DashboardController : BaseController
    {
        private readonly IDashboardService _dashboardService;
        private new readonly ILog _logger;

        public DashboardController(IDashboardService dashboardService, ILog logger)
        {
            _dashboardService = dashboardService;
            _logger = logger;
        }

        [HttpGet]
        public ActionResult Index()
        {
            var model = new DashboardViewModel
            {
                UserName = GetCurrentUserName(),
                RoleName = GetCurrentRoleName(),
                CurrentDate = DateTime.Now
            };
            return View(model);
        }

        /// <summary>Old menu link (/Dashboard/Lists) - kept so bookmarks keep working.</summary>
        [HttpGet]
        public ActionResult Lists()
        {
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<JsonResult> GetSummary(int months = 12)
        {
            try
            {
                var data = await _dashboardService.GetSummaryAsync(GetCurrentUserName(), GetCurrentRoleName(), months);
                return new JsonResult
                {
                    Data = new { success = true, data },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet,
                    MaxJsonLength = int.MaxValue
                };
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading dashboard summary", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }
    }
}
