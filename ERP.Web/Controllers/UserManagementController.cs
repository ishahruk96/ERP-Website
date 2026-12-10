// ERP.Web/Controllers/UserManagementController.cs
using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using ERP.Web.Filters;
using System.Web.Security;
using Membership = ERP.Common.Models.Membership;

namespace ERP.Web.Controllers
{
    [AuditAction(ERP.Common.Models.AuditModules.Security)]
    [CustomAuthorize("SuperAdmin,OrgAdmin")]
    public class UserManagementController : BaseController
    {
        private readonly IUserPermissionRepository _permissionRepository;
        private readonly IAdminService _adminService;
        private readonly IAccountService _accountService;
        private readonly ILog _logger;

        public UserManagementController(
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

        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetUsers(UserListFilter filter)
        {
            try
            {
                var (users, totalCount) = await _permissionRepository.GetUsersWithFilterAsync(filter);

                return Json(new
                {
                    success = true,
                    data = users,
                    totalCount = totalCount,
                    pageNumber = filter.PageNumber,
                    pageSize = filter.PageSize,
                    totalPages = (int)Math.Ceiling((double)totalCount / filter.PageSize)
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting users", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetUser(Guid id)
        {
            try
            {
                var user = await _permissionRepository.GetUserWithPermissionsAsync(id);
                if (user == null)
                    return Json(new { success = false, message = "User not found" }, JsonRequestBehavior.AllowGet);

                return Json(new { success = true, data = user }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting user {id}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetRoles()
        {
            try
            {
                var roles = await _permissionRepository.GetAllRolesAsync();
                return Json(new { success = true, data = roles }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting roles", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetProjects()
        {
            try
            {
                // Using AccountService instead of direct Dapper call
                var projects = await _accountService.GetActiveProjectsAsync();
                return Json(new { success = true, data = projects }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting projects", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> UpdateUserPermission(UserPermissionRequest request)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), request.UserId);
                if (targetDenied != null)
                    return Json(new { success = false, message = targetDenied });
                var userRole = await _permissionRepository.GetUserRoleAsync(request.UserId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return Json(new { success = false, message = "Cannot modify SuperAdmin permissions" });
                }

                var result = await _permissionRepository.SetUserProjectPermissionAsync(request);
                return Json(new
                {
                    success = result,
                    message = result ? "Permission updated successfully" : "Failed to update permission"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating user permission", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> AssignRole(AssignRoleRequest request)
        {
            try
            {
                var userRole = await _permissionRepository.GetUserRoleAsync(request.UserId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return Json(new { success = false, message = "Cannot modify SuperAdmin role" });
                }
                var denied = await RoleChangeGuard.CheckAssignOrRemoveAsync(_permissionRepository, GetCurrentRoleName(), request.UserId, request.RoleId);
                if (denied != null)
                    return Json(new { success = false, message = denied });

                var result = await _permissionRepository.AssignRoleToUserAsync(request.UserId, request.RoleId);
                return Json(new
                {
                    success = result,
                    message = result ? "Role assigned successfully" : "Failed to assign role"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error assigning role", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> RemoveRole(AssignRoleRequest request)
        {
            try
            {
                var denied = await RoleChangeGuard.CheckAssignOrRemoveAsync(_permissionRepository, GetCurrentRoleName(), request.UserId, request.RoleId);
                if (denied != null)
                    return Json(new { success = false, message = denied });
                var result = await _permissionRepository.RemoveRoleFromUserAsync(request.UserId, request.RoleId);
                return Json(new
                {
                    success = result,
                    message = result ? "Role removed successfully" : "Failed to remove role"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error removing role", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> DeactivateUser(Guid userId)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), userId);
                if (targetDenied != null)
                    return Json(new { success = false, message = targetDenied });
                var userRole = await _permissionRepository.GetUserRoleAsync(userId);
                if (userRole?.RoleName == "SuperAdmin")
                {
                    return Json(new { success = false, message = "Cannot deactivate SuperAdmin" });
                }

                if (userId == GetCurrentUserId())
                    return Json(new { success = false, message = "You can not deactivate your own account." });

                var ok = await _adminService.SetUserApprovedAsync(userId, false);
                if (ok)
                    await _permissionRepository.RevokeAllUserSessionsAsync(userId);   // signs the user out of the API as well
                return Json(new
                {
                    success = ok,
                    message = ok ? "User deactivated successfully" : "User not found"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error deactivating user", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> ActivateUser(Guid userId)
        {
            try
            {
                var targetDenied = await RoleChangeGuard.CheckTargetUserAsync(_permissionRepository, GetCurrentRoleName(), userId);
                if (targetDenied != null)
                    return Json(new { success = false, message = targetDenied });
                var ok = await _adminService.SetUserApprovedAsync(userId, true);
                return Json(new
                {
                    success = ok,
                    message = ok ? "User activated successfully" : "User not found"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error activating user", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [ValidateAjaxAntiForgeryToken]
        public async Task<JsonResult> CreateUser(RegisterRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
                {
                    return Json(new { success = false, message = "Username and password are required" });
                }

                var roleCheck = await RoleChangeGuard.CheckNewUserRoleAsync(_permissionRepository, GetCurrentRoleName(), request.RoleName);
                if (roleCheck.Error != null)
                    return Json(new { success = false, message = roleCheck.Error });
                request.RoleName = roleCheck.RoleName;

                var user = new User { UserName = request.UserName };
                if (await _adminService.CheckUserNameExistAsync(user))
                {
                    return Json(new { success = false, message = "Username already exists" });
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
                    return Json(new { success = false, message = "Registration failed" });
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

                _logger.Info($"User created successfully: {request.UserName}, ID: {userId}");

                return Json(new
                {
                    success = true,
                    data = new { UserId = userId, UserName = request.UserName },
                    message = "User created successfully"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating user", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }
    }
}