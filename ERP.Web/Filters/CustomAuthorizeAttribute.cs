// ERP.Web/Filters/CustomAuthorizeAttribute.cs
using System;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;

namespace ERP.Web.Filters
{
    public class CustomAuthorizeAttribute : AuthorizeAttribute
    {
        private string[] _allowedRoles;
        private readonly string _projectPermission;
        private readonly string _action;

        public CustomAuthorizeAttribute()
        {
            _allowedRoles = new string[0];
            _projectPermission = "";
            _action = "";
        }

        public CustomAuthorizeAttribute(string roles = "")
        {
            _allowedRoles = !string.IsNullOrEmpty(roles) ? roles.Split(',') : new string[0];
            _projectPermission = "";
            _action = "";
        }

        public CustomAuthorizeAttribute(string roles, string projectPermission, string action)
        {
            _allowedRoles = !string.IsNullOrEmpty(roles) ? roles.Split(',') : new string[0];
            _projectPermission = projectPermission ?? "";
            _action = action ?? "";
        }

        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
           // bool isAuthenticated = true;
            //httpContext.Session["UserId"] = "39DB6E64-FD58-4C61-83E3-11FEBE2406C2";
            // httpContext.Session["userName"] = "bhsoft";
            //httpContext.Session["RoleName"] = "SuperAdmin";

            if (httpContext == null)
                throw new ArgumentNullException(nameof(httpContext));

            // Check if this is a Login or Anonymous page
            var controller = httpContext.Request.RequestContext.RouteData.Values["controller"]?.ToString();
            var action = httpContext.Request.RequestContext.RouteData.Values["action"]?.ToString();

            // Skip authorization for Login, Index (if not logged in), and anonymous actions
            if (controller == "Home" && (action == "Login" || action == "Index"))
            {
                return true;
            }

            // Skip for Common controller error pages
            if (controller == "Common" && (action == "Error" || action == "AccessDenied" || action == "PageNotFound"))
            {
                return true;
            }

            // Check if user is authenticated
            if (!httpContext.User.Identity.IsAuthenticated)
                return false;

            var userId = httpContext.Session["UserId"] as string;
            var roleName = httpContext.Session["RoleName"] as string;

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(roleName))
                return false;

            // Check role-based authorization
            if (_allowedRoles != null && _allowedRoles.Length > 0)
            {
                if (!_allowedRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase))
                    return false;
            }

            // Check project permission
            if (!string.IsNullOrEmpty(_projectPermission) && !string.IsNullOrEmpty(_action))
            {
                var projectIdStr = httpContext.Request.QueryString["projectId"] ??
                                  httpContext.Request.Params["projectId"] ??
                                  httpContext.Request.Headers["ProjectId"];

                if (int.TryParse(projectIdStr, out int projectId))
                {
                    var hasPermission = CheckProjectPermission(httpContext, projectId, _action);
                    if (!hasPermission)
                        return false;
                }
            }

            return true;
        }

        private bool CheckProjectPermission(HttpContextBase httpContext, int projectId, string action)
        {
            try
            {
                var userId = httpContext.Session["UserId"] as string;
                if (string.IsNullOrEmpty(userId))
                    return false;

                var userIdGuid = Guid.Parse(userId);
                var roleName = httpContext.Session["RoleName"] as string;

                if (roleName == "SuperAdmin")
                    return true;

                var permissionRepository = DependencyResolver.Current.GetService<IUserPermissionRepository>();
                if (permissionRepository == null)
                    return false;

                return permissionRepository.HasPermissionAsync(userIdGuid, projectId, action).Result;
            }
            catch
            {
                return false;
            }
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            // A signed-in user whose role is not allowed gets "access denied", not the login page
            // (redirecting to Login made Login bounce back to the dashboard, which looked like a broken link).
            var session = filterContext.HttpContext.Session;
            var signedIn = filterContext.HttpContext.User != null && filterContext.HttpContext.User.Identity.IsAuthenticated
                           && session != null && !string.IsNullOrEmpty(session["UserId"] as string);
            if (signedIn)
            {
                var message = "Access denied: the " + (session["RoleName"] as string) + " role is not allowed to do this.";
                if (filterContext.HttpContext.Request.IsAjaxRequest())
                {
                    filterContext.Result = new JsonResult
                    {
                        Data = new { success = false, Success = false, message = message, Message = message },
                        JsonRequestBehavior = JsonRequestBehavior.AllowGet
                    };
                }
                else
                {
                    filterContext.Result = new RedirectToRouteResult(
                        new System.Web.Routing.RouteValueDictionary { { "controller", "Common" }, { "action", "AccessDenied" } });
                }
                return;
            }

            if (filterContext.HttpContext.Request.IsAjaxRequest())
            {
                filterContext.Result = new JsonResult
                {
                    Data = new { success = false, message = "Unauthorized access" },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
            }
            else
            {
                // Check if this is already a Login page to avoid infinite loop
                var controller = filterContext.RouteData.Values["controller"]?.ToString();
                var action = filterContext.RouteData.Values["action"]?.ToString();

                if (controller == "Home" && action == "Login")
                {
                    // If already on Login page, just return
                    return;
                }

                filterContext.Result = new RedirectToRouteResult(
                    new System.Web.Routing.RouteValueDictionary
                    {
                        { "controller", "Home" },
                        { "action", "Login" },
                        { "returnUrl", filterContext.HttpContext.Request.Url?.PathAndQuery }
                    });
            }
        }
    }

    // Custom AllowAnonymous attribute
    public class AnonymousAttribute : Attribute { }
}