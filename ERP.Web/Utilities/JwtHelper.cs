// ERP.Web/Utilities/JwtHelper.cs
using ERP.Data.Repositories;
using ERP.Service.Implementations;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;
using System.Web.Mvc;

namespace ERP.Web.Utilities
{
    public class JwtAuthenticationAttribute : AuthorizationFilterAttribute
    {
        private readonly string[] _allowedRoles;
        private readonly string _requiredPermission;

        public JwtAuthenticationAttribute(string roles = "", string permission = "")
        {
            _allowedRoles = !string.IsNullOrEmpty(roles) ? roles.Split(',') : new string[0];
            _requiredPermission = permission;
        }

        public override void OnAuthorization(HttpActionContext actionContext)
        {
            var authHeader = actionContext.Request.Headers.Authorization;
            if (authHeader == null || string.IsNullOrEmpty(authHeader.Parameter))
            {
                actionContext.Response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent("Missing or invalid Authorization header")
                };
                return;
            }

            var token = authHeader.Parameter;
            var jwtService = System.Web.Mvc.DependencyResolver.Current.GetService<IJwtService>();
            if (jwtService == null)
            {
                actionContext.Response = new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("Service not available")
                };
                return;
            }

            var result = jwtService.ValidateTokenAsync(token).Result;
            if (!result.IsValid)
            {
                actionContext.Response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent("Invalid or expired token")
                };
                return;
            }

            var userId = result.UserId;
            actionContext.Request.Properties["UserId"] = userId;

            // Check roles if specified
            if (_allowedRoles.Length > 0)
            {
                var permissionRepository = System.Web.Mvc.DependencyResolver.Current.GetService<IUserPermissionRepository>();
                if (permissionRepository != null)
                {
                    var role = permissionRepository.GetUserRoleAsync(userId).Result;
                    if (role == null || !_allowedRoles.Contains(role.RoleName, StringComparer.OrdinalIgnoreCase))
                    {
                        actionContext.Response = new HttpResponseMessage(HttpStatusCode.Forbidden)
                        {
                            Content = new StringContent("Insufficient permissions")
                        };
                        return;
                    }
                }
            }

            base.OnAuthorization(actionContext);
        }
    }

    public static class JwtHelper
    {
        public static string GetUserIdFromToken(string token)
        {
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwtToken = handler.ReadJwtToken(token);
                var userIdClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.NameIdentifier);
                return userIdClaim?.Value;
            }
            catch
            {
                return null;
            }
        }

        public static string GetRoleFromToken(string token)
        {
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwtToken = handler.ReadJwtToken(token);
                var roleClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Role);
                return roleClaim?.Value;
            }
            catch
            {
                return null;
            }
        }

        public static bool HasProjectPermission(string token, int projectId, string action)
        {
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwtToken = handler.ReadJwtToken(token);

                var role = jwtToken.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Role)?.Value;
                if (role == "SuperAdmin")
                    return true;

                var permClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == $"project_{action}_{projectId}");
                return permClaim != null;
            }
            catch
            {
                return false;
            }
        }
    }
}