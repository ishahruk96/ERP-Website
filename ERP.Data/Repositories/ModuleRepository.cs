using Dapper;
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public class ModuleRepository
    {
        private readonly string _connectionString;

        public ModuleRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        private IDbConnection Connection => new SqlConnection(_connectionString);
        // ---------------------------------------------------
        // MODULES (security.Modules)
        // ---------------------------------------------------
        public async Task<IEnumerable<Module>> GetModulesAsync()
        {
            using (var db = Connection)
            {
                string sql = @"SELECT * FROM security.Modules WHERE IsActive = 1 ORDER BY ModuleName";
                return await db.QueryAsync<Module>(sql);
            }
        }

        public async Task<int> CreateModuleAsync(Module model)
        {
            using (var db = Connection)
            {
                string sql = @"INSERT INTO security.Modules (ModuleName, Code, Description, IsActive)
                               VALUES(@ModuleName, @Code, @Description, @IsActive)";
                return await db.ExecuteAsync(sql, model);
            }
        }

        // ---------------------------------------------------
        // ORGANIZATION MODULES (security.OrgModules)
        // ---------------------------------------------------
        public async Task<IEnumerable<OrgModule>> GetOrgModulesAsync(int orgId)
        {
            using (var db = Connection)
            {
                string sql = @"
                    SELECT om.*, o.Name AS OrganizationName, m.ModuleName 
                    FROM security.OrgModules om
                    INNER JOIN dbo.Organizations o ON om.OrganizationId = o.Id
                    INNER JOIN security.Modules m ON om.ModuleId = m.Id
                    WHERE om.OrganizationId = @OrgId";

                return await db.QueryAsync<OrgModule>(sql, new { OrgId = orgId });
            }
        }

        public async Task<int> AssignModuleToOrganizationAsync(OrgModule model)
        {
            using (var db = Connection)
            {
                string sql = @"
                    INSERT INTO security.OrgModules 
                    (OrganizationId, ModuleId, IsEnabled, CreatedBy, CreatedDate)
                    VALUES(@OrganizationId, @ModuleId, @IsEnabled, @CreatedBy, GETUTCDATE())";

                return await db.ExecuteAsync(sql, model);
            }
        }

        // ---------------------------------------------------
        // PERMISSIONS (security.Permissions)
        // ---------------------------------------------------
        public async Task<IEnumerable<Permission>> GetPermissionsByModuleAsync(int moduleId)
        {
            using (var db = Connection)
            {
                string sql = @"
                    SELECT p.*, m.ModuleName
                    FROM security.Permissions p
                    INNER JOIN security.Modules m ON p.ModuleId = m.Id
                    WHERE p.ModuleId = @ModuleId";

                return await db.QueryAsync<Permission>(sql, new { ModuleId = moduleId });
            }
        }

        public async Task<int> CreatePermissionAsync(Permission model)
        {
            using (var db = Connection)
            {
                string sql = @"
                    INSERT INTO security.Permissions (ModuleId, Name, CreatedBy, CreatedDate)
                    VALUES(@ModuleId, @Name, @CreatedBy, GETUTCDATE())";

                return await db.ExecuteAsync(sql, model);
            }
        }

        // ---------------------------------------------------
        // ROLE PERMISSIONS (security.RolePermissions)
        // ---------------------------------------------------
        public async Task<IEnumerable<RolePermission>> GetRolePermissionsAsync(Guid roleId)
        {
            using (var db = Connection)
            {
                string sql = @"
                    SELECT rp.*, p.Name AS PermissionName, r.RoleName
                    FROM security.RolePermissions rp
                    INNER JOIN security.Permissions p ON rp.PermissionId = p.Id
                    INNER JOIN dbo.Roles r ON rp.RoleId = r.RoleId
                    WHERE rp.RoleId = @RoleId";

                return await db.QueryAsync<RolePermission>(sql, new { RoleId = roleId });
            }
        }

        public async Task<int> AssignPermissionToRoleAsync(RolePermission model)
        {
            using (var db = Connection)
            {
                string sql = @"
                    INSERT INTO security.RolePermissions 
                    (RoleId, PermissionId, ScopeType, ScopeId, CreatedBy, CreatedDate)
                    VALUES(@RoleId, @PermissionId, @ScopeType, @ScopeId, @CreatedBy, GETUTCDATE())";

                return await db.ExecuteAsync(sql, model);
            }
        }

        // ---------------------------------------------------
        // USER PROJECTS (security.UserProjects)
        // ---------------------------------------------------
        public async Task<IEnumerable<UserProject>> GetUserProjectsAsync(Guid userId)
        {
            using (var db = Connection)
            {
                string sql = @"
                    SELECT up.*, u.Name AS UserName, p.ProjectName
                    FROM security.UserProjects up
                    INNER JOIN dbo.Users u ON up.UserId = u.UserId
                    INNER JOIN dbo.Projects p ON up.ProjectId = p.Id
                    WHERE up.UserId = @UserId";

                return await db.QueryAsync<UserProject>(sql, new { UserId = userId });
            }
        }

        public async Task<int> AssignUserToProjectAsync(UserProject model)
        {
            using (var db = Connection)
            {
                string sql = @"
                    INSERT INTO security.UserProjects 
                    (UserId, ProjectId, CreatedBy, CreatedDate)
                    VALUES(@UserId, @ProjectId, @CreatedBy, GETUTCDATE())";

                return await db.ExecuteAsync(sql, model);
            }
        }
    }

}

