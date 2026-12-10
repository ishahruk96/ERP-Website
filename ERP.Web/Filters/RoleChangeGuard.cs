using ERP.Common.Security;
using ERP.Data.Repositories;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Web.Filters
{
    /// <summary>
    /// Server-side rules for creating users and assigning / removing roles (User Management page and API).
    ///  - Only a SuperAdmin may create a SuperAdmin user, or give / take away the SuperAdmin role.
    ///  - Only a SuperAdmin may change the role of a user who is a SuperAdmin.
    ///  - A new user's role must be an existing role or one of the application's known roles; previously any
    ///    name was accepted and silently created as a new role.
    /// </summary>
    public static class RoleChangeGuard
    {
        private static readonly string[] KnownRoles =
        {
            ErpRoles.SuperAdmin, ErpRoles.OrgAdmin, ErpRoles.User, ErpRoles.HR, ErpRoles.PayrollPreparer,
            ErpRoles.PayrollReviewer, ErpRoles.PayrollApprover, ErpRoles.Accountant, ErpRoles.Auditor
        };

        public class NewUserRole
        {
            public string RoleName { get; set; }
            public string Error { get; set; }
        }

        /// <summary>Validates the role requested for a new user. Empty = "User" (the existing default).</summary>
        public static async Task<NewUserRole> CheckNewUserRoleAsync(IUserPermissionRepository repo, string callerRole, string requestedRole)
        {
            var role = string.IsNullOrWhiteSpace(requestedRole) ? ErpRoles.User : requestedRole.Trim();

            var existing = (await repo.GetAllRolesAsync() ?? new System.Collections.Generic.List<ERP.Common.Models.Role>())
                .FirstOrDefault(r => string.Equals(r.RoleName, role, StringComparison.OrdinalIgnoreCase));
            var known = KnownRoles.FirstOrDefault(k => string.Equals(k, role, StringComparison.OrdinalIgnoreCase));
            if (existing == null && known == null)
                return new NewUserRole { Error = $"Role '{role}' does not exist." };
            role = existing != null ? existing.RoleName : known;

            if (ErpRoles.IsSuperAdmin(role) && !ErpRoles.IsSuperAdmin(callerRole))
                return new NewUserRole { Error = "Only a SuperAdmin can create a SuperAdmin user." };

            return new NewUserRole { RoleName = role };
        }

        /// <summary>
        /// Activate / deactivate / project permissions: only a SuperAdmin may change a user who has the SuperAdmin
        /// role (checked on every role row, so a user with older multiple-role data is covered too). Returns an error or null.
        /// </summary>
        public static async Task<string> CheckTargetUserAsync(IUserPermissionRepository repo, string callerRole, Guid userId)
        {
            if (ErpRoles.IsSuperAdmin(callerRole))
                return null;
            return await repo.UserHasRoleAsync(userId, ErpRoles.SuperAdmin) ? "Only a SuperAdmin can change a SuperAdmin user." : null;
        }

        /// <summary>Returns an error message when the caller may not give / remove this role for this user, else null.</summary>
        public static async Task<string> CheckAssignOrRemoveAsync(IUserPermissionRepository repo, string callerRole, Guid userId, Guid roleId)
        {
            if (ErpRoles.IsSuperAdmin(callerRole))
                return null;

            var role = await repo.GetRoleWithCountAsync(roleId);
            if (role == null)
                return "Role not found.";
            if (ErpRoles.IsSuperAdmin(role.RoleName))
                return "Only a SuperAdmin can assign or remove the SuperAdmin role.";
            if (await repo.UserHasRoleAsync(userId, ErpRoles.SuperAdmin))
                return "Only a SuperAdmin can change the role of a SuperAdmin user.";
            return null;
        }
    }
}
