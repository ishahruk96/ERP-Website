// ERP.Web/Handlers/JwtAuthenticationHandler.cs
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using System.Web.Http.Filters;
using System.Web.Http.Controllers;
using ERP.Service.Interfaces;
using System.Web.Mvc;
using ERP.Data.Repositories;
using log4net;
using System.Reflection;
using ERP.Service.Implementations;

namespace ERP.Web.Handlers
{
    public class JwtAuthenticationAttribute : AuthorizationFilterAttribute
    {
        private readonly string[] _allowedRoles;
        private readonly string _requiredPermission;

        public JwtAuthenticationAttribute(string roles = "", string permission = "")
        {
            _allowedRoles = !string.IsNullOrEmpty(roles) ? roles.Split(',') : new string[0];
            _requiredPermission = permission ?? "";
        }

        public override async Task OnAuthorizationAsync(HttpActionContext actionContext, CancellationToken cancellationToken)
        {
            // Check if the action or controller has [ApiAnonymous] attribute
            var hasAnonymous = actionContext.ActionDescriptor.GetCustomAttributes<ApiAnonymousAttribute>().Any() ||
                               actionContext.ControllerContext.ControllerDescriptor.GetCustomAttributes<ApiAnonymousAttribute>().Any();

            if (hasAnonymous)
            {
                // Skip authentication for anonymous endpoints
                await base.OnAuthorizationAsync(actionContext, cancellationToken);
                return;
            }

            var authHeader = actionContext.Request.Headers.Authorization;

            if (authHeader == null || string.IsNullOrEmpty(authHeader.Parameter))
            {
                actionContext.Response = actionContext.Request.CreateErrorResponse(
                    HttpStatusCode.Unauthorized, "Missing or invalid Authorization header");
                return;
            }

            var token = authHeader.Parameter;
            var jwtService = System.Web.Mvc.DependencyResolver.Current.GetService<IJwtService>();
            var userInfo = System.Web.Mvc.DependencyResolver.Current.GetService<IUserPermissionRepository>();

            if (jwtService == null)
            {
                actionContext.Response = actionContext.Request.CreateErrorResponse(
                    HttpStatusCode.InternalServerError, "Service not available");
                return;
            }

            try
            {
                // Validate the token
                var result = await jwtService.ValidateTokenAsync(token);
                var user = await userInfo.GetUserWithPermissionsAsync(result.UserId);

                if (!result.IsValid)
                {
                    actionContext.Response = actionContext.Request.CreateErrorResponse(
                        HttpStatusCode.Unauthorized, "Invalid or expired token");
                    return;
                }

                // Extract user information
                Guid userId = result.UserId;
                string userName = user?.UserName ?? string.Empty;
                string roleName = user?.RoleName ?? "User";

                // Set user identity
                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, userName),
                    new Claim(ClaimTypes.Role, roleName)
                };

                var identity = new ClaimsIdentity(claims, "JWT");
                var principal = new ClaimsPrincipal(identity);

                Thread.CurrentPrincipal = principal;
                actionContext.Request.Properties["UserId"] = userId;
                actionContext.Request.Properties["UserName"] = userName;
                actionContext.Request.Properties["RoleName"] = roleName;

                // Read-only auditor: only GET requests
                if (string.Equals(roleName, ERP.Common.Security.ErpRoles.Auditor, StringComparison.OrdinalIgnoreCase)
                    && actionContext.Request.Method != System.Net.Http.HttpMethod.Get)
                {
                    actionContext.Response = actionContext.Request.CreateErrorResponse(
                        HttpStatusCode.Forbidden, "The Auditor role has read-only access");
                    return;
                }

                // Check roles if specified
                if (_allowedRoles.Length > 0)
                {
                    if (!_allowedRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase))
                    {
                        actionContext.Response = actionContext.Request.CreateErrorResponse(
                            HttpStatusCode.Forbidden, "Insufficient permissions");
                        return;
                    }
                }

                // Check project permission if required
                if (!string.IsNullOrEmpty(_requiredPermission))
                {
                    var queryParams = actionContext.Request.GetQueryNameValuePairs();
                    var projectIdStr = queryParams
                        .FirstOrDefault(x => x.Key.Equals("projectId", StringComparison.OrdinalIgnoreCase)).Value;

                    if (string.IsNullOrEmpty(projectIdStr))
                    {
                        var routeData = actionContext.Request.GetRouteData();
                        if (routeData != null && routeData.Values.ContainsKey("projectId"))
                        {
                            projectIdStr = routeData.Values["projectId"]?.ToString();
                        }
                    }

                    if (int.TryParse(projectIdStr, out int projectId))
                    {
                        if (roleName != "SuperAdmin")
                        {
                            var permissionRepository = System.Web.Mvc.DependencyResolver.Current
                                .GetService<IUserPermissionRepository>();

                            if (permissionRepository != null)
                            {
                                var hasPermission = await permissionRepository
                                    .HasPermissionAsync(userId, projectId, _requiredPermission);

                                if (!hasPermission)
                                {
                                    actionContext.Response = actionContext.Request.CreateErrorResponse(
                                        HttpStatusCode.Forbidden, "Project permission denied");
                                    return;
                                }
                            }
                        }
                    }
                }

                await base.OnAuthorizationAsync(actionContext, cancellationToken);
            }
            catch (Exception ex)
            {
                var logger = System.Web.Mvc.DependencyResolver.Current.GetService<ILog>();
                logger?.Error("JWT Authentication failed", ex);

                actionContext.Response = actionContext.Request.CreateErrorResponse(
                    HttpStatusCode.Unauthorized, "Authentication failed");
            }
        }
    }

    // Allow Anonymous for API
    public class ApiAnonymousAttribute : Attribute { }
}