// ERP.Web/Controllers/Api/DashboardApiController.cs
using ERP.Service.Interfaces;
using ERP.Web.Handlers;
using log4net;
using System;
using System.Threading.Tasks;
using System.Web.Http;

using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    /// <summary>Main dashboard figures for API clients (same data as /Dashboard/GetSummary).</summary>
    [Http.RoutePrefix("api/dashboard")]
    [JwtAuthentication]
    public class DashboardApiController : BaseApiController
    {
        private readonly IDashboardService _dashboardService;

        public DashboardApiController()
        {
            _dashboardService = (IDashboardService)Mvc.DependencyResolver.Current.GetService(typeof(IDashboardService));
        }

        public DashboardApiController(IDashboardService dashboardService, ILog logger)
            : base()
        {
            _dashboardService = dashboardService;
            _logger = logger;
        }

        [Http.HttpGet, Http.Route("summary")]
        public async Task<IHttpActionResult> GetSummary(int months = 12)
        {
            try
            {
                var data = await _dashboardService.GetSummaryAsync(GetCurrentUserName(), GetCurrentRoleName(), months);
                return SuccessResponse(data, "Dashboard retrieved successfully");
            }
            catch (UnauthorizedAccessException ex) { return UnauthorizedResponse(ex.Message); }
            catch (Exception ex) { return ErrorResponse(ex, "Failed to load dashboard"); }
        }
    }
}
