// ERP.Web/Controllers/CommonController.cs
using ERP.Web.Filters;
using log4net;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    public class CommonController : Controller
    {
        private readonly ILog _logger;

        // Parameterless constructor for MVC
        public CommonController()
        {
            _logger = LogManager.GetLogger(typeof(CommonController));
        }

        // Constructor with dependency for DI
        public CommonController(ILog logger)
        {
            _logger = logger ?? LogManager.GetLogger(typeof(CommonController));
        }

        [Anonymous]
        public ActionResult Error()
        {
            var exception = Server.GetLastError();
            if (exception != null)
            {
                _logger.Error("Application error", exception);
                ViewBag.ErrorMessage = exception.Message;
                Server.ClearError();
            }
            else
            {
                ViewBag.ErrorMessage = "An unexpected error occurred.";
            }
            return View();
        }

        [Anonymous]
        public ActionResult AccessDenied()
        {
            Response.StatusCode = 403;
            Response.TrySkipIisCustomErrors = true;

            if (User.Identity.IsAuthenticated && Session["UserId"] != null)
            {
                _logger.Warn($"Access denied for user: {User?.Identity?.Name} to {Request.Url}");
                return View();
            }
            else
            {
                return RedirectToAction("Login", "Home");
            }
        }

        [Anonymous]
        public ActionResult PageNotFound()
        {
            Response.StatusCode = 404;
            Response.TrySkipIisCustomErrors = true;

            if (User.Identity.IsAuthenticated && Session["UserId"] != null)
            {
                _logger.Warn($"Page not found: {Request.Url}");
                return View();
            }
            else
            {
                return RedirectToAction("Login", "Home");
            }
        }
    }
}