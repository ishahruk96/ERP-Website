// ERP.Web/Controllers/BaseController.cs
using ERP.Data.Repositories;
using ERP.Web.Filters;
using log4net;
using System;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;

namespace ERP.Web.Controllers
{
    [CustomAuthorize]
    public abstract class BaseController : Controller
    {
        protected ILog _logger;
        protected IUserPermissionRepository _permissionRepository;

        // Parameterless constructor for MVC
        public BaseController()
        {
            _logger = log4net.LogManager.GetLogger(this.GetType());
            _permissionRepository = DependencyResolver.Current.GetService<IUserPermissionRepository>();
        }

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            // Get controller and action names
            var controller = filterContext.RouteData.Values["controller"]?.ToString();
            var action = filterContext.RouteData.Values["action"]?.ToString();

            // Skip authorization for Login, Index (if not logged in), and anonymous actions
            if (controller == "Home" && (action == "Login" || action == "Index"))
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            // Skip for Common controller error pages
            if (controller == "Common" && (action == "Error" || action == "AccessDenied" || action == "PageNotFound"))
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            // Check if action has Anonymous attribute
            var hasAnonymous = filterContext.ActionDescriptor.IsDefined(typeof(AnonymousAttribute), true) ||
                               filterContext.ActionDescriptor.ControllerDescriptor.IsDefined(typeof(AnonymousAttribute), true);

            if (hasAnonymous)
            {
                base.OnActionExecuting(filterContext);
                return;
            }

            //// Check authentication
            bool isAuthenticated = User.Identity.IsAuthenticated;
            var userId = Session["UserId"] as string;
            var userName = Session["UserName"] as string;
            var roleName = Session["RoleName"] as string;
            // Check authentication
            //bool isAuthenticated = true;
            //var userId = "39DB6E64-FD58-4C61-83E3-11FEBE2406C2";
            //var userName = "bhsoft";
            //var roleName = "SuperAdmin";

            if (!isAuthenticated || string.IsNullOrEmpty(userId))
            {
                HandleUnauthorizedRequest(filterContext);
                return;
            }

            ViewBag.UserId = userId;
            ViewBag.UserName = userName;
            ViewBag.RoleName = roleName;

            // Read-only auditor: may open pages and load data, but never change anything
            if (ERP.Common.Security.ErpRoles.IsReadOnly(roleName) && !IsReadOnlyRequest(filterContext))
            {
                const string msg = "Access denied: the Auditor role has read-only access.";
                var request = filterContext.HttpContext.Request;
                if (request.IsAjaxRequest() || !string.Equals(request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
                    filterContext.Result = new JsonResult { Data = new { success = false, Success = false, message = msg, Message = msg }, JsonRequestBehavior = JsonRequestBehavior.AllowGet };
                else
                    filterContext.Result = new RedirectToRouteResult(new System.Web.Routing.RouteValueDictionary { { "controller", "Common" }, { "action", "AccessDenied" } });
                return;
            }

            base.OnActionExecuting(filterContext);
        }

        // POST actions an auditor may call (queries only).
        private static readonly string[] ReadOnlyPostPrefixes = { "Get", "Search", "Filter", "Load", "Export", "Download", "Print", "Preview", "Check" };
        // GET actions that open a data-entry form or change data.
        private static readonly string[] ChangingGetPrefixes = { "Create", "Add", "Edit", "Update", "Save", "Delete", "Remove", "Approve", "Reject",
                                                                 "Submit", "Review", "Lock", "Generate", "Regenerate", "Process", "PaySal", "Cancel",
                                                                 "Assign", "Activate", "Deactivate", "Disburse", "Bulk", "Reverse", "Import" };

        private static bool IsReadOnlyRequest(ActionExecutingContext ctx)
        {
            var action = ctx.ActionDescriptor.ActionName ?? "";
            if (string.Equals(ctx.HttpContext.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
                return !ChangingGetPrefixes.Any(p => action.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            return ReadOnlyPostPrefixes.Any(p => action.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        }

        private void HandleUnauthorizedRequest(ActionExecutingContext filterContext)
        {
            if (filterContext.HttpContext.Request.IsAjaxRequest())
            {
                filterContext.Result = new JsonResult
                {
                    Data = new { success = false, message = "Session expired. Please login again." },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
            }
            else
            {
                Session.Clear();
                Session.Abandon();
                FormsAuthentication.SignOut();

                filterContext.Result = new RedirectToRouteResult(
                    new System.Web.Routing.RouteValueDictionary
                    {
                        { "controller", "Home" },
                        { "action", "Login" },
                        { "returnUrl", filterContext.HttpContext.Request.Url?.PathAndQuery }
                    });
            }
        }

        protected Guid GetCurrentUserId()
        {
            var userIdStr = Session["UserId"] as string;
            if (Guid.TryParse(userIdStr, out Guid userId))
            {
                return userId;
            }
            throw new InvalidOperationException("User ID not found in session");
        }

        protected string GetCurrentUserName()
        {
            return Session["UserName"] as string ?? User.Identity.Name ?? string.Empty;
        }

        protected string GetCurrentRoleName()
        {
            return Session["RoleName"] as string ?? string.Empty;
        }

        protected bool HasProjectPermission(int projectId, string action)
        {
            var userId = GetCurrentUserId();
            var roleName = GetCurrentRoleName();

            if (roleName == "SuperAdmin")
                return true;

            if (_permissionRepository == null)
                return false;

            return _permissionRepository.HasPermissionAsync(userId, projectId, action).Result;
        }
    }
}