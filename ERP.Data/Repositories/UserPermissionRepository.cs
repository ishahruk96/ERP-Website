// ERP.Data/Repositories/UserPermissionRepository.cs
using ERP.Common.Models;
using Dapper;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using log4net;

namespace ERP.Data.Repositories
{
    public class UserPermissionRepository : IUserPermissionRepository
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(UserPermissionRepository));

        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }

        public async Task<List<UserProjectPermission>> GetUserProjectPermissionsAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    SELECT 
                        p.ProjectID AS ProjectId,
                        p.Name AS ProjectName,
                        ISNULL(up.CanView, 1) AS CanView,
                        ISNULL(up.CanCreate, 0) AS CanCreate,
                        ISNULL(up.CanEdit, 0) AS CanEdit,
                        ISNULL(up.CanDelete, 0) AS CanDelete,
                        ISNULL(up.CanApprove, 0) AS CanApprove
                    FROM [Account].[Projects] p
                    LEFT JOIN [security].[UserPermissions] up ON p.ProjectID = up.ProjectId AND up.UserId = @UserId
                    WHERE p.IsActive = 1 AND p.IsDeleted = 0
                    AND (up.IsActive = 1 OR up.IsActive IS NULL)";

                var result = await con.QueryAsync<UserProjectPermission>(sql, new { UserId = userId });
                return result.ToList();
            }
        }

        public async Task<bool> SetUserProjectPermissionAsync(UserPermissionRequest request)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    IF EXISTS (SELECT 1 FROM [security].[UserPermissions] WHERE UserId = @UserId AND ProjectId = @ProjectId)
                    BEGIN
                        UPDATE [security].[UserPermissions]
                        SET CanView = @CanView, CanCreate = @CanCreate, CanEdit = @CanEdit, 
                            CanDelete = @CanDelete, CanApprove = @CanApprove, UpdatedDate = GETDATE()
                        WHERE UserId = @UserId AND ProjectId = @ProjectId
                    END
                    ELSE
                    BEGIN
                        INSERT INTO [security].[UserPermissions]
                        (UserId, ProjectId, CanView, CanCreate, CanEdit, CanDelete, CanApprove, CreatedDate)
                        VALUES (@UserId, @ProjectId, @CanView, @CanCreate, @CanEdit, @CanDelete, @CanApprove, GETDATE())
                    END";

                var result = await con.ExecuteAsync(sql, request);
                return result > 0;
            }
        }

        public async Task<bool> RemoveUserProjectPermissionAsync(Guid userId, int projectId)
        {
            using (var con = CreateConnection())
            {
                string sql = "UPDATE [security].[UserPermissions] SET IsActive = 0, UpdatedDate = GETDATE() WHERE UserId = @UserId AND ProjectId = @ProjectId";
                var result = await con.ExecuteAsync(sql, new { UserId = userId, ProjectId = projectId });
                return result > 0;
            }
        }

        public async Task<bool> HasPermissionAsync(Guid userId, int projectId, string action)
        {
            using (var con = CreateConnection())
            {
                // Check if user has role SuperAdmin
                var roleCheck = await con.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM security.aspnet_UsersInRoles ur 
                      INNER JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                      WHERE ur.UserId = @UserId AND r.RoleName = 'SuperAdmin'",
                    new { UserId = userId });

                if (roleCheck > 0)
                    return true;

                // Check specific permission
                string sql = @"
                    SELECT COUNT(*) FROM [security].[UserPermissions]
                    WHERE UserId = @UserId AND ProjectId = @ProjectId AND IsActive = 1";

                switch (action.ToLower())
                {
                    case "view": sql += " AND CanView = 1"; break;
                    case "create": sql += " AND CanCreate = 1"; break;
                    case "edit": sql += " AND CanEdit = 1"; break;
                    case "delete": sql += " AND CanDelete = 1"; break;
                    case "approve": sql += " AND CanApprove = 1"; break;
                    default: return false;
                }

                var result = await con.ExecuteScalarAsync<int>(sql, new { UserId = userId, ProjectId = projectId });
                return result > 0;
            }
        }

        public async Task<List<int>> GetUserAccessibleProjectIdsAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                // Check if SuperAdmin
                var isSuperAdmin = await con.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM security.aspnet_UsersInRoles ur 
                      INNER JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                      WHERE ur.UserId = @UserId AND r.RoleName = 'SuperAdmin'",
                    new { UserId = userId });

                if (isSuperAdmin > 0)
                {
                    var allProjects = await con.QueryAsync<int>("SELECT ProjectID FROM [Account].[Projects] WHERE IsActive = 1 AND IsDeleted = 0");
                    return allProjects.ToList();
                }

                var projectIds = await con.QueryAsync<int>(
                    @"SELECT ProjectId FROM [security].[UserPermissions] 
                      WHERE UserId = @UserId AND IsActive = 1 AND CanView = 1",
                    new { UserId = userId });

                return projectIds.ToList();
            }
        }

        public async Task<UsersInRole> GetUserRoleAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                var result = await con.QueryFirstOrDefaultAsync<UsersInRole>(
                    @"SELECT ur.UserId, ur.RoleId, r.RoleName 
                      FROM security.aspnet_UsersInRoles ur
                      INNER JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                      WHERE ur.UserId = @UserId",
                    new { UserId = userId });

                return result;
            }
        }

        public async Task<List<Role>> GetAllRolesAsync()
        {
            using (var con = CreateConnection())
            {
                var result = await con.QueryAsync<Role>("SELECT * FROM security.aspnet_Roles ORDER BY RoleName");
                return result.ToList();
            }
        }

        public async Task<bool> CreateRoleAsync(CreateRoleRequest request)
        {
            using (var con = CreateConnection())
            {
                var appId = await con.ExecuteScalarAsync<Guid>("SELECT TOP 1 ApplicationId FROM security.aspnet_Applications");

                string sql = @"
                    INSERT INTO security.aspnet_Roles
                    (ApplicationId, RoleId, RoleName, LoweredRoleName, Description)
                    VALUES (@ApplicationId, NEWID(), @RoleName, @LoweredRoleName, @Description)";

                var result = await con.ExecuteAsync(sql, new
                {
                    ApplicationId = appId,
                    RoleName = request.RoleName,
                    LoweredRoleName = request.RoleName.ToLower(),
                    Description = request.Description
                });

                return result > 0;
            }
        }

        public async Task<bool> UpdateRoleAsync(UpdateRoleRequest request)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    UPDATE security.aspnet_Roles
                    SET RoleName = @RoleName, LoweredRoleName = @LoweredRoleName, Description = @Description
                    WHERE RoleId = @RoleId";

                var result = await con.ExecuteAsync(sql, new
                {
                    RoleId = request.RoleId,
                    RoleName = request.RoleName,
                    LoweredRoleName = request.RoleName.ToLower(),
                    Description = request.Description
                });

                return result > 0;
            }
        }

        public async Task<bool> DeleteRoleAsync(Guid roleId)
        {
            using (var con = CreateConnection())
            {
                var userCount = await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM security.aspnet_UsersInRoles WHERE RoleId = @RoleId",
                    new { RoleId = roleId });

                if (userCount > 0)
                    throw new InvalidOperationException("Cannot delete role with assigned users");

                string sql = "DELETE FROM security.aspnet_Roles WHERE RoleId = @RoleId";
                var result = await con.ExecuteAsync(sql, new { RoleId = roleId });
                return result > 0;
            }
        }

        /// <summary>
        /// Gives the user this role as their ONLY role (the application works with one role per user).
        /// Previously a second role was added next to the old one and the login picked one of them at random.
        /// </summary>
        public async Task<bool> AssignRoleToUserAsync(Guid userId, Guid roleId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    await con.ExecuteAsync("DELETE FROM security.aspnet_UsersInRoles WHERE UserId = @UserId AND RoleId <> @RoleId",
                        new { UserId = userId, RoleId = roleId }, tran);
                    var exists = await con.ExecuteScalarAsync<int>(
                        "SELECT COUNT(*) FROM security.aspnet_UsersInRoles WHERE UserId = @UserId AND RoleId = @RoleId",
                        new { UserId = userId, RoleId = roleId }, tran);
                    if (exists == 0)
                        await con.ExecuteAsync("INSERT INTO security.aspnet_UsersInRoles (UserId, RoleId) VALUES (@UserId, @RoleId)",
                            new { UserId = userId, RoleId = roleId }, tran);
                    tran.Commit();
                    return true;
                }
            }
        }

        /// <summary>True when the user has a role with this name (any of their roles).</summary>
        public async Task<bool> UserHasRoleAsync(Guid userId, string roleName)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM security.aspnet_UsersInRoles ur
                    INNER JOIN security.aspnet_Roles r ON r.RoleId = ur.RoleId
                    WHERE ur.UserId = @userId AND r.LoweredRoleName = LOWER(@roleName)", new { userId, roleName }) > 0;
        }

        public async Task<bool> RemoveRoleFromUserAsync(Guid userId, Guid roleId)
        {
            using (var con = CreateConnection())
            {
                string sql = "DELETE FROM security.aspnet_UsersInRoles WHERE UserId = @UserId AND RoleId = @RoleId";
                var result = await con.ExecuteAsync(sql, new { UserId = userId, RoleId = roleId });
                return result > 0;
            }
        }

        public async Task<RoleWithCount> GetRoleWithCountAsync(Guid roleId)
        {
            using (var con = CreateConnection())
            {
                var result = await con.QueryFirstOrDefaultAsync<RoleWithCount>(
                    @"SELECT r.RoleId, r.RoleName, r.Description, 
                      COUNT(ur.UserId) AS UserCount
                      FROM security.aspnet_Roles r
                      LEFT JOIN security.aspnet_UsersInRoles ur ON r.RoleId = ur.RoleId
                      WHERE r.RoleId = @RoleId
                      GROUP BY r.RoleId, r.RoleName, r.Description",
                    new { RoleId = roleId });

                return result;
            }
        }

        public async Task<(List<RoleWithCount> Roles, int TotalCount)> GetRolesWithFilterAsync(RoleListFilter filter)
        {
            using (var con = CreateConnection())
            {
                var whereClauses = new List<string>();
                var parameters = new DynamicParameters();

                if (!string.IsNullOrEmpty(filter.SearchText))
                {
                    whereClauses.Add("(r.RoleName LIKE @SearchText OR r.Description LIKE @SearchText)");
                    parameters.Add("@SearchText", $"%{filter.SearchText}%");
                }

                string whereSql = whereClauses.Any() ? "WHERE " + string.Join(" AND ", whereClauses) : "";

                int offset = (filter.PageNumber - 1) * filter.PageSize;

                string sqlCount = $@"
                    SELECT COUNT(DISTINCT r.RoleId)
                    FROM security.aspnet_Roles r
                    {whereSql}";

                string sqlData = $@"
                    SELECT 
                        r.RoleId, 
                        r.RoleName, 
                        r.Description,
                        COUNT(ur.UserId) AS UserCount,
                        CASE WHEN r.RoleName IN ('SuperAdmin', 'OrgAdmin', 'User') THEN 1 ELSE 0 END AS IsSystemRole
                    FROM security.aspnet_Roles r
                    LEFT JOIN security.aspnet_UsersInRoles ur ON r.RoleId = ur.RoleId
                    {whereSql}
                    GROUP BY r.RoleId, r.RoleName, r.Description
                    ORDER BY r.RoleName
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", filter.PageSize);

                var totalCount = await con.ExecuteScalarAsync<int>(sqlCount, parameters);
                var roles = await con.QueryAsync<RoleWithCount>(sqlData, parameters);

                return (roles.ToList(), totalCount);
            }
        }

        public async Task<(List<UserWithPermissions> Users, int TotalCount)> GetUsersWithFilterAsync(UserListFilter filter)
        {
            using (var con = CreateConnection())
            {
                var whereClauses = new List<string>();
                var parameters = new DynamicParameters();

                whereClauses.Add("u.IsAnonymous = 0");

                if (!string.IsNullOrEmpty(filter.SearchText))
                {
                    whereClauses.Add("(u.UserName LIKE @SearchText OR c.FullName LIKE @SearchText OR c.Email LIKE @SearchText OR c.Phone LIKE @SearchText)");
                    parameters.Add("@SearchText", $"%{filter.SearchText}%");
                }

                if (!string.IsNullOrEmpty(filter.RoleName))
                {
                    whereClauses.Add("r.RoleName = @RoleName");
                    parameters.Add("@RoleName", filter.RoleName);
                }

                if (filter.IsActive.HasValue)
                {
                    whereClauses.Add("m.IsApproved = @IsActive");
                    parameters.Add("@IsActive", filter.IsActive.Value);
                }

                if (filter.ProjectId.HasValue)
                {
                    whereClauses.Add("EXISTS (SELECT 1 FROM [security].[UserPermissions] up WHERE up.UserId = u.UserId AND up.ProjectId = @ProjectId AND up.IsActive = 1)");
                    parameters.Add("@ProjectId", filter.ProjectId.Value);
                }

                string whereSql = whereClauses.Any() ? "WHERE " + string.Join(" AND ", whereClauses) : "";

                int offset = (filter.PageNumber - 1) * filter.PageSize;

                string sqlCount = $@"
                    SELECT COUNT(DISTINCT u.UserId)
                    FROM security.aspnet_Users u
                    INNER JOIN security.aspnet_Membership m ON u.UserId = m.UserId
                    LEFT JOIN security.Contacts c ON u.UserId = c.userId
                    LEFT JOIN security.aspnet_UsersInRoles ur ON u.UserId = ur.UserId
                    LEFT JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                    {whereSql}";

                string sqlData = $@"
                    SELECT DISTINCT
                        u.UserId,
                        u.UserName,
                        m.Email,
                        c.FullName,
                        c.Phone,
                        r.RoleName,
                        m.IsApproved AS IsActive,
                        m.LastLoginDate
                    FROM security.aspnet_Users u
                    INNER JOIN security.aspnet_Membership m ON u.UserId = m.UserId
                    LEFT JOIN security.Contacts c ON u.UserId = c.userId
                    LEFT JOIN security.aspnet_UsersInRoles ur ON u.UserId = ur.UserId
                    LEFT JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                    {whereSql}
                    ORDER BY u.UserName
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", filter.PageSize);

                var totalCount = await con.ExecuteScalarAsync<int>(sqlCount, parameters);
                var users = await con.QueryAsync<UserWithPermissions>(sqlData, parameters);

                foreach (var user in users)
                {
                    user.ProjectPermissions = await GetUserProjectPermissionsAsync(user.UserId);
                }

                return (users.ToList(), totalCount);
            }
        }

        public async Task<UserWithPermissions> GetUserWithPermissionsAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                var user = await con.QueryFirstOrDefaultAsync<UserWithPermissions>(
                    @"SELECT 
                        u.UserId, u.UserName, m.Email, c.FullName, c.Phone,
                        r.RoleName, m.IsApproved AS IsActive, m.LastLoginDate
                    FROM security.aspnet_Users u
                    INNER JOIN security.aspnet_Membership m ON u.UserId = m.UserId
                    LEFT JOIN security.Contacts c ON u.UserId = c.userId
                    LEFT JOIN security.aspnet_UsersInRoles ur ON u.UserId = ur.UserId
                    LEFT JOIN security.aspnet_Roles r ON ur.RoleId = r.RoleId
                    WHERE u.UserId = @UserId",
                    new { UserId = userId });

                if (user != null)
                {
                    user.ProjectPermissions = await GetUserProjectPermissionsAsync(userId);
                }

                return user;
            }
        }

        public async Task<int> GetUserCountByRoleAsync(Guid roleId)
        {
            using (var con = CreateConnection())
            {
                return await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM security.aspnet_UsersInRoles WHERE RoleId = @RoleId",
                    new { RoleId = roleId });
            }
        }

        // Session Methods
        public async Task<bool> StoreRefreshTokenAsync(Guid userId, string refreshToken, DateTime expiryDate)
        {
            using (var con = CreateConnection())
            {
                string invalidateSql = "UPDATE [security].[UserSessions] SET IsActive = 0 WHERE UserId = @UserId AND IsActive = 1";
                await con.ExecuteAsync(invalidateSql, new { UserId = userId });

                string sql = @"
                    INSERT INTO [security].[UserSessions]
                    (UserId, Token, RefreshToken, ExpiryDate, RefreshTokenExpiry, CreatedDate, IsActive)
                    VALUES (@UserId, '', @RefreshToken, @ExpiryDate, @RefreshTokenExpiry, GETDATE(), 1)";

                var result = await con.ExecuteAsync(sql, new
                {
                    UserId = userId,
                    RefreshToken = refreshToken,
                    ExpiryDate = DateTime.UtcNow.AddMinutes(30),
                    RefreshTokenExpiry = expiryDate
                });

                return result > 0;
            }
        }

        public async Task<UserSession> GetSessionByRefreshTokenAsync(string refreshToken)
        {
            using (var con = CreateConnection())
            {
                return await con.QueryFirstOrDefaultAsync<UserSession>(
                    "SELECT * FROM [security].[UserSessions] WHERE RefreshToken = @RefreshToken AND IsActive = 1",
                    new { RefreshToken = refreshToken });
            }
        }

        public async Task<bool> RevokeRefreshTokenAsync(string refreshToken)
        {
            using (var con = CreateConnection())
            {
                string sql = "UPDATE [security].[UserSessions] SET IsActive = 0 WHERE RefreshToken = @RefreshToken";
                var result = await con.ExecuteAsync(sql, new { RefreshToken = refreshToken });
                return result > 0;
            }
        }

        public async Task<bool> RevokeAllUserSessionsAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                string sql = "UPDATE [security].[UserSessions] SET IsActive = 0 WHERE UserId = @UserId";
                var result = await con.ExecuteAsync(sql, new { UserId = userId });
                return result > 0;
            }
        }

        public async Task<bool> UpdateLastActivityAsync(Guid userId)
        {
            using (var con = CreateConnection())
            {
                string sql = "UPDATE [security].[UserSessions] SET LastActivityDate = GETDATE() WHERE UserId = @UserId AND IsActive = 1";
                var result = await con.ExecuteAsync(sql, new { UserId = userId });
                return result > 0;
            }
        }
    }
}