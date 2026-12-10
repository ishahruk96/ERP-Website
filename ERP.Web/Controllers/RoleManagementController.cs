// ERP.Web/Controllers/RoleManagementController.cs
using ERP.Common.Models;
using ERP.Data.Repositories;
using log4net;
using System;
using System.Threading.Tasks;
using System.Web.Mvc;
using ERP.Web.Filters;
using System.Web.Security;

namespace ERP.Web.Controllers
{
    [AuditAction(ERP.Common.Models.AuditModules.Security)]
    [CustomAuthorize("SuperAdmin")]
    public class RoleManagementController : BaseController
    {
        private readonly IUserPermissionRepository _permissionRepository;
        private readonly ILog _logger;

        public RoleManagementController(IUserPermissionRepository permissionRepository, ILog logger)
        {
            _permissionRepository = permissionRepository;
            _logger = logger;
        }

        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetRoles(RoleListFilter filter)
        {
            try
            {
                var (roles, totalCount) = await _permissionRepository.GetRolesWithFilterAsync(filter);

                return Json(new
                {
                    success = true,
                    data = roles,
                    totalCount = totalCount,
                    pageNumber = filter.PageNumber,
                    pageSize = filter.PageSize,
                    totalPages = (int)Math.Ceiling((double)totalCount / filter.PageSize)
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting roles", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetRole(Guid id)
        {
            try
            {
                var role = await _permissionRepository.GetRoleWithCountAsync(id);
                if (role == null)
                    return Json(new { success = false, message = "Role not found" }, JsonRequestBehavior.AllowGet);

                return Json(new { success = true, data = role }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting role {id}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> CreateRole(CreateRoleRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.RoleName))
                    return Json(new { success = false, message = "Role name is required" });

                var roles = await _permissionRepository.GetAllRolesAsync();
                if (roles.Exists(r => r.RoleName.Equals(request.RoleName, StringComparison.OrdinalIgnoreCase)))
                    return Json(new { success = false, message = "Role already exists" });

                var result = await _permissionRepository.CreateRoleAsync(request);
                return Json(new
                {
                    success = result,
                    message = result ? "Role created successfully" : "Failed to create role"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating role", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> UpdateRole(UpdateRoleRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.RoleName))
                    return Json(new { success = false, message = "Role name is required" });

                var role = await _permissionRepository.GetRoleWithCountAsync(request.RoleId);
                if (role?.IsSystemRole == true)
                    return Json(new { success = false, message = "Cannot modify system roles" });

                var result = await _permissionRepository.UpdateRoleAsync(request);
                return Json(new
                {
                    success = result,
                    message = result ? "Role updated successfully" : "Failed to update role"
                });
            }
            catch (Exception ex)
            {
                _logger.Error("Error updating role", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteRole(Guid id)
        {
            try
            {
                var role = await _permissionRepository.GetRoleWithCountAsync(id);
                if (role?.IsSystemRole == true)
                    return Json(new { success = false, message = "Cannot delete system roles" });

                var result = await _permissionRepository.DeleteRoleAsync(id);
                return Json(new
                {
                    success = result,
                    message = result ? "Role deleted successfully" : "Failed to delete role"
                });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting role", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }
    }
}