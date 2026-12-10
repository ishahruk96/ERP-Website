// ERP.Web/Controllers/Api/BaseApiController.cs
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Web.Http;
using System.Web.Http.Controllers;
using log4net;
using ERP.Service.Interfaces;
using System.Web.Mvc;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;
using ERP.Data.Repositories;

namespace ERP.Web.Controllers.Api
{
    // Remove [Http.RoutePrefix("api")] from base class
    // Each derived controller will define its own route prefix
    public abstract class BaseApiController : Http.ApiController
    {
        protected ILog _logger;
        protected IUserPermissionRepository _permissionRepository;

        public BaseApiController()
        {
            _logger = LogManager.GetLogger(this.GetType());
            _permissionRepository = Mvc.DependencyResolver.Current.GetService<IUserPermissionRepository>();
        }

        protected Guid GetCurrentUserId()
        {
            if (Request.Properties.ContainsKey("UserId"))
            {
                var userIdStr = Request.Properties["UserId"]?.ToString();
                if (Guid.TryParse(userIdStr, out Guid userId1))
                    return userId1;
            }

            var principal = User as ClaimsPrincipal;
            var userIdClaim = principal?.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out Guid userId))
                return userId;

            throw new UnauthorizedAccessException("User ID not found");
        }

        protected string GetCurrentUserName()
        {
            if (Request.Properties.ContainsKey("UserName"))
            {
                return Request.Properties["UserName"]?.ToString() ?? string.Empty;
            }

            var principal = User as ClaimsPrincipal;
            return principal?.Identity?.Name ?? string.Empty;
        }

        protected string GetCurrentRoleName()
        {
            if (Request.Properties.ContainsKey("RoleName"))
            {
                return Request.Properties["RoleName"]?.ToString() ?? string.Empty;
            }

            var principal = User as ClaimsPrincipal;
            var roleClaim = principal?.FindFirst(ClaimTypes.Role);
            return roleClaim?.Value ?? string.Empty;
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

        protected IHttpActionResult UnauthorizedResponse(string message = "Unauthorized")
        {
            return Content(HttpStatusCode.Unauthorized, new ApiResponse<bool>
            {
                Success = false,
                Message = message,
                Data = false
            });
        }

        protected IHttpActionResult ForbiddenResponse(string message = "Insufficient permissions")
        {
            return Content(HttpStatusCode.Forbidden, new ApiResponse<bool>
            {
                Success = false,
                Message = message,
                Data = false
            });
        }

        protected IHttpActionResult BadRequestResponse(string message = "Invalid request")
        {
            return Content(HttpStatusCode.BadRequest, new ApiResponse<bool>
            {
                Success = false,
                Message = message,
                Data = false
            });
        }

        protected IHttpActionResult NotFoundResponse(string message = "Resource not found")
        {
            return Content(HttpStatusCode.NotFound, new ApiResponse<bool>
            {
                Success = false,
                Message = message,
                Data = false
            });
        }

        protected IHttpActionResult SuccessResponse<T>(T data, string message = "Success")
        {
            return Ok(new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data
            });
        }

        /// <summary>
        /// Business-rule / validation errors from the services -> 400 with their message; anything else -> 500 with
        /// a generic text (SQL and internal error details are logged, never returned).
        /// </summary>
        protected IHttpActionResult ErrorResponse(Exception ex, string message = "An error occurred")
        {
            if (ERP.Web.Filters.SafeError.IsBusinessError(ex))
            {
                _logger.Warn($"{message}: {ex.Message}");
                return Content(HttpStatusCode.BadRequest, new ApiResponse<bool>
                {
                    Success = false,
                    Message = ERP.Web.Filters.SafeError.Message(ex),
                    Data = false
                });
            }
            _logger.Error(message, ex);
            return Content(HttpStatusCode.InternalServerError, new ApiResponse<bool>
            {
                Success = false,
                Message = $"{message}. {ERP.Web.Filters.SafeError.Generic}",
                Data = false
            });
        }

        protected IHttpActionResult SuccessResponseWithPagination<T>(T data, int totalCount, int pageNumber, int pageSize, string message = "Success")
        {
            return Ok(new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            });
        }
    }

    // API Response Model
    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public T Data { get; set; }
        public int? TotalCount { get; set; }
        public int? PageNumber { get; set; }
        public int? PageSize { get; set; }
        public int? TotalPages { get; set; }
    }

    // API Login Request
    public class ApiLoginRequest
    {
        public string UserName { get; set; }
        public string Password { get; set; }
        public bool RememberMe { get; set; }
    }

    // API Token Response
    public class ApiTokenResponse
    {
        public string Token { get; set; }
        public string RefreshToken { get; set; }
        public Guid UserId { get; set; }
        public string UserName { get; set; }
        public string RoleName { get; set; }
        public DateTime ExpiresAt { get; set; }
        public List<string> Permissions { get; set; }
        public List<ProjectPermissionDto> ProjectPermissions { get; set; }
    }

    public class ProjectPermissionDto
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public bool CanApprove { get; set; }
    }
}