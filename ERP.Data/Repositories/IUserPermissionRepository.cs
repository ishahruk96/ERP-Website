// ERP.Data/Repositories/IUserPermissionRepository.cs
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IUserPermissionRepository
    {
        // Permissions
        Task<List<UserProjectPermission>> GetUserProjectPermissionsAsync(Guid userId);
        Task<bool> SetUserProjectPermissionAsync(UserPermissionRequest request);
        Task<bool> RemoveUserProjectPermissionAsync(Guid userId, int projectId);
        Task<bool> HasPermissionAsync(Guid userId, int projectId, string action);
        Task<List<int>> GetUserAccessibleProjectIdsAsync(Guid userId);
        Task<UsersInRole> GetUserRoleAsync(Guid userId);
        Task<List<Role>> GetAllRolesAsync();
        Task<bool> CreateRoleAsync(CreateRoleRequest request);
        Task<bool> UpdateRoleAsync(UpdateRoleRequest request);
        Task<bool> DeleteRoleAsync(Guid roleId);
        Task<bool> AssignRoleToUserAsync(Guid userId, Guid roleId);
        Task<bool> UserHasRoleAsync(Guid userId, string roleName);
        Task<bool> RemoveRoleFromUserAsync(Guid userId, Guid roleId);
        Task<RoleWithCount> GetRoleWithCountAsync(Guid roleId);
        Task<(List<RoleWithCount> Roles, int TotalCount)> GetRolesWithFilterAsync(RoleListFilter filter);
        Task<(List<UserWithPermissions> Users, int TotalCount)> GetUsersWithFilterAsync(UserListFilter filter);
        Task<UserWithPermissions> GetUserWithPermissionsAsync(Guid userId);
        Task<int> GetUserCountByRoleAsync(Guid roleId);

        // Sessions
        Task<bool> StoreRefreshTokenAsync(Guid userId, string refreshToken, DateTime expiryDate);
        Task<UserSession> GetSessionByRefreshTokenAsync(string refreshToken);
        Task<bool> RevokeRefreshTokenAsync(string refreshToken);
        Task<bool> RevokeAllUserSessionsAsync(Guid userId);
        Task<bool> UpdateLastActivityAsync(Guid userId);
    }
}