// ERP.Web/Controllers/Api/UserManagementApiController.cs
using System;
using ERP.Web.Filters;
using System.Threading.Tasks;
using System.Web.Http;
using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using ERP.Web.Handlers;
using log4net;
using System.Web.Mvc;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/users")]
    [ApiAuditAction(ERP.Common.Models.AuditModules.Security)]
    [JwtAuthentication("SuperAdmin,OrgAdmin")]
    public class UserManagementApiController : BaseApiController
    {
        private new readonly IUserPermissionRepository _permissionRepository;
        private readonly IAdminService _adminService;
        private readonly IAccountService _accountService;

        public UserManagementApiController()
        {
            _permissionRepository = Mvc.DependencyResolver.Current.GetService<IUserPermissionRepository>();
            _adminService = Mvc.DependencyResolver.Current.GetService<IAdminService>();
            _accountService = Mvc.DependencyResolver.Current.GetService<IAccountService>();
        }

        public UserManagementApiController(
            IUserPermissionRepository permissionRepository,
            IAdminService adminService,
            IAccountService accountService,
            ILog logger)
        {
            _permissionRepository = permissionRepository;
            _adminService = adminService;
            _accountService = accountService;
            _logger = logger;
        }

        [Http.HttpGet]
        [Http.Route("")]
        public async Task<IHttpActionResult> GetUsers(
            [Http.FromUri] int pageNumber = 1,
            [Http.FromUri] int pageSize = 10,
            [Http.FromUri] string searchTerm = null,
            [Http.FromUri] string role = null,
            [Http.FromUri] bool? isActive = null)
        {
            try
            {
                var filter = new UserListFilter
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    SearchText = searchTerm, // Use SearchText instead of SearchTerm
                    RoleName = role, // Use RoleName instead of Role
                    IsActive = isActive
                };

                var (users, totalCount) = await _permissionRepository.GetUsersWithFilterAsync(filter);

                return SuccessResponseWithPagination(users, totalCount, pageNumber, pageSize, "Users retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting users", ex);
                return ErrorResponse(ex, "Failed to retrieve users");
            }
        }

        [Http.HttpGet]
        [Http.Route("{id:guid}")]
        public async Task<IHttpActionResult> GetUser(Guid id)
        {
            try
            {
                var user = await _permissionRepository.GetUserWithPermissionsAsync(id);
                if (user == null)
                    return NotFoundResponse("User not found");

                return SuccessResponse(user, "User retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting user {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve user");
            }
        }

        [Http.HttpGet]
        [Http.Route("roles")]
        public async Task<IHttpActionResult> GetRoles()
        {
            try
            {
                var roles = await _permissionRepository.GetAllRolesAsync();
                return SuccessResponse(roles, "Roles retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting roles", ex);
                return ErrorResponse(ex, "Failed to retrieve roles");
            }
        }

        [Http.HttpPost]
        [Http.Route("")]
        public async Task<IHttpActionResult> CreateUser([Http.FromBody] RegisterRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
                {
                    return BadRequestResponse("Username and password are required");
                }

                var roleCheck = await RoleChangeGuard.CheckNewUserRoleAsync(_permissionRepository, GetCurrentRoleName(), request.RoleName);
                if (roleCheck.Error != null)
                    return BadRequestResponse(roleCheck.Error);
                request.RoleName = roleCheck.RoleName;

                var user = new User { UserName = request.UserName };
                if (await _adminService.CheckUserNameExistAsync(user))
                {
                    return BadRequestResponse("Username already exists");
                }

                var newUser = new User
                {
                    UserName = request.UserName,
                    Email = request.Email,
                    Password = request.Password,
                    RoleName = request.RoleName ?? "User",
                    IsAnonymous = false,
                    LastActivityDate = DateTime.Now
                };

                var userId = await _adminService.RegisterAsyncMembership(newUser, newUser.RoleName, request.Email);

                if (userId == Guid.Empty)
                {
                    return BadRequestResponse("Registration failed");
                }

                var contact = new Contact
                {
                    UserId = userId,
                    FullName = request.FullName ?? request.UserName,
                    UserName = request.UserName,
                    Phone = request.Phone,
                    Email = request.Email,
                    CreateDate = DateTime.Now
                };
                await _adminService.CreateContactAsync(contact);

                if (request.ProjectIds != null && request.ProjectIds.Count > 0)
                {
                    foreach (var projectId in request.ProjectIds)
                    {
                        await _permissionRepository.SetUserProjectPermissionAsync(new UserPermissionRequest
                        {
                            UserId = userId,
                            ProjectId = projectId,
                            CanView = true,
                            CanCreate = true,
                            CanEdit = true,
                            CanDelete = true,
                            CanApprove = true
                        });
                    }
                }

                _logger.Info($"User created successfully via API: {request.UserName}, ID: {userId}");

                return SuccessResponse(new { UserId = userId, UserName = request.UserName }, "User created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating user", ex);
                return ErrorResponse(ex, "Failed to create user");
            }
        }

        [Http.HttpPost]
        [Http.Route("{userId:guid}/permissions")]
        public async Task<IHttpActionResult> UpdateUserPermission(Guid userId, [Http.FromBody] UserPermissionRequest request)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), userId);
                if (targetDenied != null)
                    return BadRequestResponse(targetDenied);
                var userRole = await _permissionRepository.GetUserRoleAsync(userId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return BadRequestResponse("Cannot modify SuperAdmin permissions");
                }

                request.UserId = userId;
                var result = await _permissionRepository.SetUserProjectPermissionAsync(request);

                return SuccessResponse(new { Success = result }, result ? "Permission updated successfully" : "Failed to update permission");
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating user permission", ex);
                return ErrorResponse(ex, "Failed to update permission");
            }
        }

        [Http.HttpPost]
        [Http.Route("{userId:guid}/assign-role")]
        public async Task<IHttpActionResult> AssignRole(Guid userId, [Http.FromBody] AssignRoleRequest request)
        {
            try
            {
                if (await _permissionRepository.GetUserWithPermissionsAsync(userId) == null)
                    return NotFoundResponse("User not found");

                var userRole = await _permissionRepository.GetUserRoleAsync(userId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return BadRequestResponse("Cannot modify SuperAdmin role");
                }

                var denied = await RoleChangeGuard.CheckAssignOrRemoveAsync(_permissionRepository, GetCurrentRoleName(), userId, request.RoleId);
                if (denied != null)
                    return BadRequestResponse(denied);

                request.UserId = userId;
                var result = await _permissionRepository.AssignRoleToUserAsync(userId, request.RoleId);

                return SuccessResponse(new { Success = result }, result ? "Role assigned successfully" : "Failed to assign role");
            }
            catch (Exception ex)
            {
                _logger.Error("Error assigning role", ex);
                return ErrorResponse(ex, "Failed to assign role");
            }
        }

        [Http.HttpDelete]
        [Http.Route("{userId:guid}/remove-role")]
        public async Task<IHttpActionResult> RemoveRole(Guid userId, [Http.FromUri] Guid roleId)
        {
            try
            {
                var denied = await RoleChangeGuard.CheckAssignOrRemoveAsync(_permissionRepository, GetCurrentRoleName(), userId, roleId);
                if (denied != null)
                    return BadRequestResponse(denied);
                var result = await _permissionRepository.RemoveRoleFromUserAsync(userId, roleId);
                return SuccessResponse(new { Success = result }, result ? "Role removed successfully" : "Failed to remove role");
            }
            catch (Exception ex)
            {
                _logger.Error("Error removing role", ex);
                return ErrorResponse(ex, "Failed to remove role");
            }
        }

        [Http.HttpPost]
        [Http.Route("{userId:guid}/activate")]
        public async Task<IHttpActionResult> ActivateUser(Guid userId)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), userId);
                if (targetDenied != null)
                    return BadRequestResponse(targetDenied);
                var ok = await _adminService.SetUserApprovedAsync(userId, true);
                if (!ok) return NotFoundResponse("User not found");
                return SuccessResponse(new { Success = true }, "User activated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error activating user", ex);
                return ErrorResponse(ex, "Failed to activate user");
            }
        }

        [Http.HttpPost]
        [Http.Route("{userId:guid}/deactivate")]
        public async Task<IHttpActionResult> DeactivateUser(Guid userId)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), userId);
                if (targetDenied != null)
                    return BadRequestResponse(targetDenied);
                var userRole = await _permissionRepository.GetUserRoleAsync(userId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return BadRequestResponse("Cannot deactivate SuperAdmin");
                }

                if (userId == GetCurrentUserId())
                    return BadRequestResponse("You can not deactivate your own account.");

                var ok = await _adminService.SetUserApprovedAsync(userId, false);
                if (!ok) return NotFoundResponse("User not found");
                await _permissionRepository.RevokeAllUserSessionsAsync(userId);
                return SuccessResponse(new { Success = true }, "User deactivated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error deactivating user", ex);
                return ErrorResponse(ex, "Failed to deactivate user");
            }
        }
    }
}