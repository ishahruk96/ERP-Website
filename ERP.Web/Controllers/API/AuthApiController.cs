// ERP.Web/Controllers/Api/AuthApiController.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Http;
using ERP.Common.Models;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using ERP.Web.Handlers;
using ERP.Web.Filters;
using log4net;
using System.Web.Mvc;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;
using ERP.Data.Repositories;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/auth")]
    public class AuthApiController : BaseApiController
    {
        private readonly IAdminService _adminService;
        private readonly IJwtService _jwtService;
        private new readonly IUserPermissionRepository _permissionRepository; // Use 'new' to hide base

        public AuthApiController()
        {
            _adminService = Mvc.DependencyResolver.Current.GetService<IAdminService>();
            _jwtService = Mvc.DependencyResolver.Current.GetService<IJwtService>();
            _permissionRepository = Mvc.DependencyResolver.Current.GetService<IUserPermissionRepository>();
        }

        public AuthApiController(IAdminService adminService, IJwtService jwtService, IUserPermissionRepository permissionRepository, ILog logger)
        {
            _adminService = adminService;
            _jwtService = jwtService;
            _permissionRepository = permissionRepository;
            _logger = logger;
        }

        [Http.HttpPost]
        [Http.Route("login")]
        [ApiAnonymous]
        public async Task<IHttpActionResult> Login([Http.FromBody] ApiLoginRequest request)
        {
            try
            {
                // Log that we're receiving the request
                _logger.Info($"Login request received for user: {request?.UserName}");

                if (string.IsNullOrEmpty(request?.UserName) || string.IsNullOrEmpty(request?.Password))
                {
                    return BadRequestResponse("Username and password are required");
                }

                var (isSuccess, userId, roleName, userName) = await _adminService.ValidateUser(request.UserName, request.Password);

                if (!isSuccess)
                {
                    _logger.Warn($"Failed login attempt for user: {request.UserName}");
                    await LoginAudit.WriteAsync(null, request.UserName, null, false, "/api/auth/login");
                    return UnauthorizedResponse("Invalid credentials or account is not approved");
                }

                // Get user permissions for projects
                var permissions = await _permissionRepository.GetUserProjectPermissionsAsync(userId);

                // Generate JWT token
                var tokenResponse = await _jwtService.GenerateTokenAsync(userId, userName, roleName, permissions);

                // Update last activity
                await _permissionRepository.UpdateLastActivityAsync(userId);

                // Build permission list
                var projectPermissions = new List<ProjectPermissionDto>();

                foreach (var perm in permissions)
                {
                    projectPermissions.Add(new ProjectPermissionDto
                    {
                        ProjectId = perm.ProjectId,
                        ProjectName = $"Project {perm.ProjectId}",
                        CanView = perm.CanView,
                        CanCreate = perm.CanCreate,
                        CanEdit = perm.CanEdit,
                        CanDelete = perm.CanDelete,
                        CanApprove = perm.CanApprove
                    });
                }

                // Create permissions list
                var permissionList = new List<string>();
                foreach (var perm in permissions)
                {
                    if (perm.CanView) permissionList.Add($"view_{perm.ProjectId}");
                    if (perm.CanCreate) permissionList.Add($"create_{perm.ProjectId}");
                    if (perm.CanEdit) permissionList.Add($"edit_{perm.ProjectId}");
                    if (perm.CanDelete) permissionList.Add($"delete_{perm.ProjectId}");
                    if (perm.CanApprove) permissionList.Add($"approve_{perm.ProjectId}");
                }

                var response = new ApiTokenResponse
                {
                    Token = tokenResponse.Token,
                    RefreshToken = tokenResponse.RefreshToken,
                    UserId = userId,
                    UserName = userName,
                    RoleName = roleName,
                    ExpiresAt = tokenResponse.ExpiresAt,
                    Permissions = permissionList,
                    ProjectPermissions = projectPermissions
                };

                _logger.Info($"User logged in successfully via API: {userName}, Role: {roleName}");
                await LoginAudit.WriteAsync(userId, userName, roleName, true, "/api/auth/login");

                return SuccessResponse(response, "Login successful");
            }
            catch (Exception ex)
            {
                _logger.Error("Error during API login", ex);
                return ErrorResponse(ex, "An error occurred during login");
            }
        }

        [Http.HttpPost]
        [Http.Route("refresh-token")]
        [ApiAnonymous]
        public async Task<IHttpActionResult> RefreshToken([Http.FromBody] RefreshTokenRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.RefreshToken))
                {
                    return BadRequestResponse("Refresh token is required");
                }

                var tokenResponse = await _jwtService.RefreshTokenAsync(request.RefreshToken);

                return SuccessResponse(tokenResponse, "Token refreshed successfully");
            }
            catch (UnauthorizedAccessException ex)
            {
                return UnauthorizedResponse(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.Error("Error refreshing token", ex);
                return ErrorResponse(ex, "An error occurred while refreshing token");
            }
        }

        [Http.HttpPost]
        [Http.Route("logout")]
        public async Task<IHttpActionResult> Logout()
        {
            try
            {
                var userId = GetCurrentUserId();
                await _permissionRepository.RevokeAllUserSessionsAsync(userId);

                _logger.Info($"User logged out via API: {userId}");
                return SuccessResponse(true, "Logout successful");
            }
            catch (Exception ex)
            {
                _logger.Error("Error during API logout", ex);
                return ErrorResponse(ex, "An error occurred during logout");
            }
        }

        [Http.HttpGet]
        [Http.Route("validate")]
        public IHttpActionResult ValidateToken()
        {
            try
            {
                var userId = GetCurrentUserId();
                var userName = GetCurrentUserName();
                var roleName = GetCurrentRoleName();

                return SuccessResponse(new
                {
                    UserId = userId,
                    UserName = userName,
                    RoleName = roleName,
                    IsAuthenticated = true
                }, "Token is valid");
            }
            catch (Exception)
            {
                return UnauthorizedResponse("Token is invalid or expired");
            }
        }
    }

    public class RefreshTokenRequest
    {
        public string RefreshToken { get; set; }
    }
}