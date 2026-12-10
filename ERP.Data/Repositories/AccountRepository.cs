using ERP.Common.Models;
using Dapper;
//using Microsoft.Data.SqlClient;
//using Microsoft.EntityFramework;
//using Microsoft.Extensions.Configuration;
//using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System;
using System.Data.SqlClient;
using System.Configuration;
using log4net;
using System.Linq;

namespace ERP.Data.Repositories
{
    public class AccountRepository : IAccountRepository
    {
        //private readonly ILogger<AccountRepository> _logger;
        private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountRepository));
        public AccountRepository()
        {
        }
        //private SqlConnection CreateConnection()
        //{
        //    return new SqlConnection(_configuration.GetConnectionString("DefaultConnection"));
        //}
        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }


        #region Account Type

        public async Task<IEnumerable<AccountType>> GetAllAccountTypeAsync()
        {
            var sql = "SELECT * FROM [Account].[AccountTypes] ORDER BY AccountTypeID DESC";
            try
            {
                using (var connection = CreateConnection())
                {
                    return await connection.QueryAsync<AccountType>(sql);
                }
               
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching Account Types", ex);
                throw;
            }
        }

        public async Task<AccountType> GetAccountTypeByIdAsync(int id)
        {
            var sql = "SELECT * FROM [Account].[AccountTypes] WHERE AccountTypeID = @Id";
            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryFirstOrDefaultAsync<AccountType>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountType by ID: {id}. Message: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<int> AddAccountTypeAsync(AccountType entity)
        {
            var sql = @"
        INSERT INTO [Account].[AccountTypes] (TypeName, NormalBalance, Description)
        OUTPUT INSERTED.AccountTypeID
        VALUES (@TypeName, @NormalBalance, @Description)";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    var newId = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"AccountType added successfully with ID: {newId}");
                    return newId;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error inserting AccountType: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateAccountTypeAsync(AccountType entity)
        {
            var sql = @"
        UPDATE [Account].[AccountTypes]
        SET TypeName = @TypeName, 
            NormalBalance = @NormalBalance, 
            Description = @Description
        WHERE AccountTypeID = @AccountTypeID";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    var rowsAffected = await connection.ExecuteAsync(sql, entity);

                    if (rowsAffected > 0)
                    {
                        _logger.Info($"AccountType updated successfully. ID: {entity.AccountTypeID}");
                        return true;
                    }
                    else
                    {
                        _logger.Warn($"No AccountType found to update. ID: {entity.AccountTypeID}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating AccountType ID: {entity.AccountTypeID}. Message: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<(bool Success, string Message)> DeleteAccountTypeAsync(int id)
        {
            const string checkSql = @"
        SELECT COUNT(*) 
        FROM [Account].[AccountHeads]
        WHERE AccountTypeID = @Id AND IsDeleted = 0;";

            const string deleteSql = @"
        DELETE FROM [Account].[AccountTypes]
        WHERE AccountTypeID = @Id;";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    // Check if any AccountHeads exist for this AccountType
                    var count = await connection.ExecuteScalarAsync<int>(checkSql, new { Id = id });

                    if (count > 0)
                    {
                        _logger.Warn($"Cannot delete AccountType ID: {id}. Heads exist.");
                        return (false, "Cannot delete this Account Type because related Account Heads exist. Please delete those first.");
                    }

                    // Perform delete
                    var rowsAffected = await connection.ExecuteAsync(deleteSql, new { Id = id });

                    if (rowsAffected > 0)
                    {
                        _logger.Info($"AccountType deleted successfully. ID: {id}");
                        return (true, "Account Type deleted successfully.");
                    }
                    else
                    {
                        _logger.Warn($"No AccountType found to delete. ID: {id}");
                        return (false, "No Account Type found with the given ID.");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting AccountType ID: {id}. Message: {ex.Message}", ex);
                return (false, "An unexpected error occurred while deleting the Account Type.");
            }
        }


        public async Task<AccountType> GetAccountTypeByHeadIdAsync(int headId)
        {
            var sql = @"
        SELECT t.*
        FROM [Account].[AccountHeads] h
        INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
        WHERE h.HeadID = @HeadId AND h.IsDeleted = 0";

            using (var connection = CreateConnection())
                return await connection.QueryFirstOrDefaultAsync<AccountType>(sql, new { HeadId = headId });
        }

        public async Task<bool> TypeNameExistsAsync(string typeName, int? excludeId = null)
        {
            var sql = @"SELECT COUNT(1) 
                FROM [Account].[AccountTypes] 
                WHERE TypeName = @TypeName";

            if (excludeId.HasValue)
                sql += " AND AccountTypeID <> @ExcludeId";

            try
            {
                using (var connection = CreateConnection())
                {
                    var count = await connection.ExecuteScalarAsync<int>(sql, new { TypeName = typeName, ExcludeId = excludeId });
                    return count > 0;
                }
                
            }
            catch (Exception ex)
            {
                _logger.Error("Error checking duplicate AccountType name: {TypeName}",ex);
                throw;
            }
        }

        #endregion

        #region Account Head

        public async Task<IEnumerable<AccountHead>> GetAllAccountHeadAsync()
        {
            const string sql = @"
        SELECT 
            h.HeadID,
            h.HeadName,
            h.Description,
            h.CreatedDate,
            h.UpdatedDate,
            h.IsActive,
            h.IsDeleted,
            h.AccountTypeID,
            t.TypeName AS AccountTypeName
        FROM [Account].[AccountHeads] h
        INNER JOIN [Account].[AccountTypes] t 
            ON h.AccountTypeID = t.AccountTypeID
        WHERE h.IsDeleted = 0 AND h.IsActive = 1";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryAsync<AccountHead>(sql);
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountHeads: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<AccountHead> GetAccountHeadByIdAsync(int id)
        {
            const string sql = @"
        SELECT 
            h.HeadID,
            h.HeadName,
            h.Description,
            h.CreatedDate,
            h.UpdatedDate,
            h.IsActive,
            h.IsDeleted,
            h.AccountTypeID,
            t.TypeName AS AccountTypeName
        FROM [Account].[AccountHeads] h
        INNER JOIN [Account].[AccountTypes] t 
            ON h.AccountTypeID = t.AccountTypeID
        WHERE h.HeadID = @Id AND h.IsDeleted = 0 AND h.IsActive = 1";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryFirstOrDefaultAsync<AccountHead>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountHead by ID {id}: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<int> AddAccountHeadAsync(AccountHead entity)
        {
            const string sql = @"
        INSERT INTO [Account].[AccountHeads] 
        (HeadName, Description, CreatedDate, CreatedBy, IsActive, IsDeleted, AccountTypeID)
        VALUES (@HeadName, @Description, @CreatedDate, @CreatedBy, @IsActive, @IsDeleted, @AccountTypeID)";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    int rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"AccountHead added successfully: {entity.HeadName}");
                    return rows;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding AccountHead: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<int> UpdateAccountHeadAsync(AccountHead entity)
        {
            const string sqlSelect = @"SELECT * FROM [Account].[AccountHeads] WHERE HeadID = @HeadID AND IsDeleted = 0";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    var existing = await connection.QueryFirstOrDefaultAsync<AccountHead>(sqlSelect, new { entity.HeadID });
                    if (existing == null)
                        return 0;

                    existing.HeadName = entity.HeadName ?? existing.HeadName;
                    existing.Description = entity.Description ?? existing.Description;
                    existing.AccountTypeID = entity.AccountTypeID != 0 ? entity.AccountTypeID : existing.AccountTypeID;
                    existing.UpdatedDate = DateTime.Now;
                    existing.UpdatedBy = entity.UpdatedBy;
                    existing.IsActive = entity.IsActive;
                    existing.IsDeleted = entity.IsDeleted;

                    const string sqlUpdate = @"
                UPDATE [Account].[AccountHeads]
                SET HeadName = @HeadName,
                    Description = @Description,
                    AccountTypeID = @AccountTypeID,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy,
                    IsActive = @IsActive,
                    IsDeleted = @IsDeleted
                WHERE HeadID = @HeadID";

                    int rows = await connection.ExecuteAsync(sqlUpdate, existing);
                    _logger.Info($"AccountHead updated successfully. ID: {entity.HeadID}");
                    return rows;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating AccountHead ID: {entity.HeadID}. {ex.Message}", ex);
                throw;
            }
        }

        public async Task<(bool Success, string Message)> DeleteAccountHeadAsync(int id, Guid updatedBy)
        {
            const string checkSql = @"SELECT COUNT(*) FROM [Account].[Accounts] WHERE HeadID = @Id AND IsDeleted = 0";
            const string deleteSql = @"
        UPDATE [Account].[AccountHeads]
        SET IsActive = 0, IsDeleted = 1, UpdatedBy = @UpdatedBy, UpdatedDate = GETDATE()
        WHERE HeadID = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    int count = await connection.ExecuteScalarAsync<int>(checkSql, new { Id = id });

                    if (count > 0)
                    {
                        _logger.Warn($"Cannot delete AccountHead {id}, linked Accounts exist.");
                        return (false, "Cannot delete this Account Head because related Accounts exist.");
                    }

                    int rows = await connection.ExecuteAsync(deleteSql, new { Id = id, UpdatedBy = updatedBy });
                    if (rows > 0)
                    {
                        _logger.Info($"AccountHead soft deleted. ID: {id}");
                        return (true, "Account Head deleted successfully.");
                    }

                    return (false, "No Account Head found.");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting AccountHead ID {id}: {ex.Message}", ex);
                throw;
            }
        }
        public async Task<AccountHead> GetAccountHeadByNameAndTypeAsync(string headName, int accountTypeId)
        {
            var sql = @"SELECT * FROM [Account].[AccountHeads]
          WHERE HeadName = @HeadName AND AccountTypeID = @AccountTypeID";
            using (var connection = CreateConnection())
                return await connection.QueryFirstOrDefaultAsync<AccountHead>(sql, new { HeadName = headName, AccountTypeID = accountTypeId });
        }

        public async Task<int> ReactivateAccountHeadAsync(int headId)
        {
            var sql = @"UPDATE [Account].[AccountHeads]
         SET IsActive = 1, IsDeleted = 0, UpdatedDate = @UpdatedDate
         WHERE HeadID = @HeadID";
            using (var connection = CreateConnection())
                return await connection.ExecuteAsync(sql, new { HeadID = headId, UpdatedDate = DateTime.Now });
        }
        public async Task<IEnumerable<AccountHead>> GetAccountHeadsByTypeIdAsync(int typeId)
        {
            var sql = @"
                       SELECT h.*, t.TypeName AS AccountTypeName
                       FROM [Account].[AccountHeads] h
                       INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
                       WHERE h.AccountTypeID = @TypeId AND h.IsDeleted = 0";

            using (var connection = CreateConnection())
                return await connection.QueryAsync<AccountHead>(sql, new { TypeId = typeId });
        }


        #endregion

        #region Account

        public async Task<IEnumerable<Account>> GetAllAccountAsync()
        {
            const string sql = @"
        SELECT 
            a.*, h.HeadName, t.TypeName, 
            p.Name AS ProjectName, o.Name AS OrganizationName
        FROM [Account].[Accounts] a
        INNER JOIN [Account].[AccountHeads] h ON a.HeadID = h.HeadID
        INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
        LEFT JOIN [Account].[Projects] p ON a.ProjectId = p.ProjectID
        LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
        WHERE a.IsDeleted = 0 AND a.IsActive = 1";

            using (var connection = CreateConnection())
            {
                await connection.OpenAsync();
                return await connection.QueryAsync<Account>(sql);
            }
        }

        public async Task<Account> GetAccountByIdAsync(int id)
        {
            const string sql = @"
        SELECT 
            a.*, h.HeadName, t.TypeName, t.AccountTypeID, 
            p.Name AS ProjectName, o.Name AS OrganizationName
        FROM [Account].[Accounts] a
        INNER JOIN [Account].[AccountHeads] h ON a.HeadID = h.HeadID
        INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
        LEFT JOIN [Account].[Projects] p ON a.ProjectId = p.ProjectID
        LEFT JOIN [Account].[Organizations] o ON p.OrganizationID = o.OrganizationID
        WHERE a.AccountID = @Id AND a.IsDeleted = 0";

            using (var connection = CreateConnection())
            {
                await connection.OpenAsync();
                return await connection.QueryFirstOrDefaultAsync<Account>(sql, new { Id = id });
            }
        }

        public async Task<int> AddAccountAsync(Account entity)
        {
            const string sql = @"
        INSERT INTO [Account].[Accounts]
        (HeadID, ProjectId, CompanyId, AccountName, AccountCode, Description, 
         CreatedDate, CreatedBy, IsActive, IsDeleted)
        VALUES
        (@HeadID, @ProjectId, @CompanyId, @AccountName, @AccountCode, @Description, 
         @CreatedDate, @CreatedBy, @IsActive, @IsDeleted)";

            using (var connection = CreateConnection())
            {
                await connection.OpenAsync();
                return await connection.ExecuteAsync(sql, entity);
            }
        }

        public async Task<int> UpdateAccountAsync(Account entity)
        {
            var existing = await GetAccountByIdAsync(entity.AccountID);
            if (existing == null)
                throw new Exception("Account not found");

            existing.HeadID = entity.HeadID != 0 ? entity.HeadID : existing.HeadID;
            existing.ProjectId = entity.ProjectId != 0 ? entity.ProjectId : existing.ProjectId;
            existing.CompanyId = entity.CompanyId != 0 ? entity.CompanyId : existing.CompanyId;
            existing.AccountName = entity.AccountName ?? existing.AccountName;
            existing.AccountCode = entity.AccountCode ?? existing.AccountCode;
            existing.Description = entity.Description ?? existing.Description;
            existing.UpdatedDate = DateTime.Now;
            existing.UpdatedBy = entity.UpdatedBy ?? existing.UpdatedBy;
            existing.IsActive = entity.IsActive;
            existing.IsDeleted = entity.IsDeleted;

            const string sql = @"
        UPDATE [Account].[Accounts]
        SET 
            HeadID = @HeadID,
            ProjectId = @ProjectId,
            CompanyId = @CompanyId,
            AccountName = @AccountName,
            AccountCode = @AccountCode,
            Description = @Description,
            UpdatedDate = @UpdatedDate,
            UpdatedBy = @UpdatedBy,
            IsActive = @IsActive,
            IsDeleted = @IsDeleted
        WHERE AccountID = @AccountID";

            using (var connection = CreateConnection())
            {
                await connection.OpenAsync();
                return await connection.ExecuteAsync(sql, existing);
            }
        }
        public async Task<(bool Success, string Message)> DeleteAccountAsync(int id, Guid updatedBy)
        {
            const string checkSql = @"
                          SELECT COUNT(*) 
                          FROM [Account].[TransactionDetails]
                          WHERE AccountID = @Id;
                      ";

            const string softDeleteSql = @"
                              UPDATE [Account].[Accounts]
                              SET 
                                  IsActive = 0,
                                  IsDeleted = 1,
                                  UpdatedBy = @UpdatedBy,
                                  UpdatedDate = GETDATE()
                              WHERE AccountID = @Id;
                          ";

            try
            {
                using (var connection = CreateConnection())
                {

                    // 1️⃣ Check if any TransactionDetails exist for this Account
                    var count = await connection.ExecuteScalarAsync<int>(checkSql, new { Id = id });

                    if (count > 0)
                    {
                        _logger.Warn("Cannot delete Account ID: {Id}. TransactionDetails exist.");
                        return (false, "Cannot delete this Account because related Transaction Details exist. Please delete those transactions first.");
                    }

                    // 2️⃣ Perform soft delete
                    var rowsAffected = await connection.ExecuteAsync(softDeleteSql, new { Id = id, UpdatedBy = updatedBy });

                    if (rowsAffected > 0)
                    {
                        _logger.Info("Account soft deleted successfully. ID: {Id}");
                        return (true, "Account deleted (soft delete) successfully.");
                    }
                    else
                    {
                        _logger.Warn("No Account found to delete. ID: {Id}");
                        return (false, "No Account found with the given ID.");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting Account ID: {Id}", ex);
                throw;
            }
        }

        public async Task<IEnumerable<Account>> GetAccountByHeadIdAsync(int headId)
        {
            const string sql = @"
                          SELECT *
                          FROM [Account].[Accounts]
                          WHERE HeadID = @HeadID
                            AND IsActive = 1
                            AND IsDeleted = 0
                          ORDER BY AccountName;
                      ";

            try
            {
                using (var connection = CreateConnection())
                {
                    var accounts = await connection.QueryAsync<Account>(sql, new { HeadID = headId });
                    return accounts;
                }
                    
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching Accounts for HeadID: {HeadID}", ex);
                throw;
            }
        }


        public async Task<string> GenerateAccountCodeAsync(int typeId, int headId)
        {
            // Step 1: Get Account Type and Head
            string typeQuery = "SELECT TOP 1 TypeName FROM [Account].[AccountTypes] WHERE AccountTypeID = @TypeId";
            string headQuery = "SELECT TOP 1 HeadName FROM [Account].[AccountHeads] WHERE HeadID = @HeadId";

            using (var connection = CreateConnection())
            { 
                var typeName = await connection.QueryFirstOrDefaultAsync<string>(typeQuery, new { TypeId = typeId });
                var headName = await connection.QueryFirstOrDefaultAsync<string>(headQuery, new { HeadId = headId });

                if (string.IsNullOrEmpty(typeName) || string.IsNullOrEmpty(headName))
                    return null;

                // Step 2: Generate prefix
                string typePrefix = typeName.Length >= 2 ? typeName.Substring(0, 2).ToUpper() : typeName.ToUpper();
                string headPrefix = headName.Length >= 2 ? headName.Substring(0, 2).ToUpper() : headName.ToUpper();
                string prefix = $"{typePrefix}{headPrefix}-";

                // Step 3: next number = highest number already used with this PREFIX + 1.
                // AccountCode is unique across all accounts and two heads can share the same 2-letter
                // prefix (e.g. "Salary Expense" / "Sales Expense"), so counting accounts per head produced
                // duplicate codes and a unique-key violation on save.
                string maxQuery = @"
                    SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(AccountCode, LEN(@Prefix) + 1, 20) AS INT)), 0)
                    FROM [Account].[Accounts]
                    WHERE AccountCode LIKE @Pattern";
                int lastNumber = await connection.ExecuteScalarAsync<int>(maxQuery,
                    new { Prefix = prefix, Pattern = prefix.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%" });

                string accountCode = $"{prefix}{lastNumber + 1:D4}"; // 0001, 0002 etc.

                return accountCode;

            }
        }


        #endregion


        #region ORGANIZATION

        // ---------------- ORGANIZATION ----------------

        public async Task<IEnumerable<Organization>> GetAllOrganizationsAsync()
        {
            const string sql = @"SELECT * FROM [Account].[Organizations]
                             WHERE IsDeleted = 0 AND IsActive = 1
                             ORDER BY Name";
            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Organization>(sql);
            }
           
        }

        public async Task<Organization> GetOrganizationByIdAsync(int id)
        {
            const string sql = @"SELECT * FROM [Account].[Organizations]
                             WHERE OrganizationID = @Id AND IsDeleted = 0";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<Organization>(sql, new { Id = id });
            }

                
        }

        public async Task<int> CreateOrganizationAsync(Organization model)
        {
            const string sql = @"INSERT INTO [Account].[Organizations]
                            (Name, Description, CreatedDate, CreatedBy, IsActive, IsDeleted)
                             VALUES (@Name, @Description, @CreatedDate, @CreatedBy, 1, 0);
                             SELECT CAST(SCOPE_IDENTITY() as int);";

            using (var connection = CreateConnection())
            {
                return await connection.ExecuteScalarAsync<int>(sql, model);
            }

              
        }

        public async Task<bool> UpdateOrganizationAsync(Organization model)
        {
            const string sql = @"UPDATE [Account].[Organizations]
                             SET Name = @Name,
                                 Description = @Description,
                                 IsActive = @IsActive
                             WHERE OrganizationID = @OrganizationID";
            using (var connection = CreateConnection())
            {

                return await connection.ExecuteAsync(sql, model) > 0;
            }

        }

        public async Task<(bool Success, string Message)> DeleteOrganizationAsync(int id)
        {
            try
            {
                // Check related Projects exist
                const string checkSql = @"SELECT COUNT(*) FROM [Account].[Projects] 
                                      WHERE OrganizationID = @Id AND IsDeleted = 0";

                using (var connection = CreateConnection())
                {

                    int count = await connection.ExecuteScalarAsync<int>(checkSql, new { Id = id });
                    if (count > 0)
                        return (false, "Cannot delete this Organization because related Projects exist.");

                    // Soft delete
                    const string deleteSql = @"UPDATE [Account].[Organizations]
                                       SET IsDeleted = 1, IsActive = 0
                                       WHERE OrganizationID = @Id";

                    await connection.ExecuteAsync(deleteSql, new { Id = id });
                    return (true, "Organization deleted successfully (soft delete).");
                }

            }
            catch (Exception ex)
            {
                _logger.Error("Error deleting Organization ID: {Id}", ex);
                return (false, "Error deleting Organization: " + ex.Message);
            }
        }

        public async Task<Organization> GetOrgByIdAsync(int orgId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"SELECT OrganizationID, Name, Description, CreatedDate, CreatedBy, IsActive, IsDeleted
                       FROM [Account].[Organizations]
                       WHERE OrganizationID = @OrgID AND IsDeleted = 0";
                return await con.QueryFirstOrDefaultAsync<Organization>(sql, new { OrganizationID = orgId });
            }
               
        }

        public async Task<IEnumerable<Organization>> GetAllOrganizationAsync()
        {
            var sql = @"SELECT * FROM [Account].[Organizations]
                             WHERE IsDeleted = 0 AND IsActive = 1;";
            try
            {
                using (var connection = CreateConnection())
                {
                    return await connection.QueryAsync<Organization>(sql);

                }
            }
            catch (Exception ex)
            {
                _logger.Error( "Error fetching all Organization",ex);
                throw;
            }
        }

        #endregion

        #region PROJECT

        // ---------------- PROJECT ----------------

        public async Task<IEnumerable<Project>> GetAllProjectsAsync()
        {
            const string sql = @"
        SELECT p.ProjectID, p.OrganizationID, p.Name, p.Description, 
               p.StartDate, p.EndDate, p.IsActive, p.IsDeleted,
               o.Name AS OrgName
        FROM [Account].[Projects] p
        INNER JOIN [Account].[Organizations] o 
            ON p.OrganizationID = o.OrganizationID
        WHERE p.IsDeleted = 0 AND p.IsActive = 1
        ORDER BY p.Name";

            using (var connection = CreateConnection())
                return await connection.QueryAsync<Project>(sql);
        }

        public async Task<Project> GetProjectByProIdAsync(int id)
        {
            const string sql = @"
        SELECT p.ProjectID, p.OrganizationID, p.Name, p.Description, 
               p.StartDate, p.EndDate, p.IsActive, p.IsDeleted,
               o.Name AS OrgName
        FROM [Account].[Projects] p
        INNER JOIN [Account].[Organizations] o 
            ON p.OrganizationID = o.OrganizationID
        WHERE p.ProjectID = @Id AND p.IsDeleted = 0";

            using (var connection = CreateConnection())
                return await connection.QueryFirstOrDefaultAsync<Project>(sql, new { Id = id });
        }

        public async Task<int> CreateProjectAsync(Project model)
        {
            const string sql = @"INSERT INTO [Account].[Projects]
                            (OrganizationID, Name, Description, StartDate, EndDate, IsActive, IsDeleted)
                             VALUES (@OrganizationID, @Name, @Description, @StartDate, @EndDate, 1, 0);
                             SELECT CAST(SCOPE_IDENTITY() as int);";

            using (var connection = CreateConnection())
                return await connection.ExecuteScalarAsync<int>(sql, model);
        }

        public async Task<bool> UpdateProjectAsync(Project model)
        {
            const string sql = @"UPDATE [Account].[Projects]
                             SET Name = @Name,
                                 Description = @Description,
                                 StartDate = @StartDate,
                                 EndDate = @EndDate,
                                 IsActive = @IsActive
                             WHERE ProjectID = @ProjectID";


            using (var connection = CreateConnection())
                return await connection.ExecuteAsync(sql, model) > 0;
        }

        public async Task<(bool Success, string Message)> DeleteProjectAsync(int id)
        {
            try
            {
                // Check related transactions or accounts
                const string checkSql = @"
                SELECT COUNT(*) FROM [Account].[Transactions] WHERE ProjectID = @Id AND IsDeleted = 0
                UNION ALL
                SELECT COUNT(*) FROM [Account].[Accounts] WHERE ProjectId = @Id AND IsDeleted = 0";

                using (var connection = CreateConnection())
                {
                    var counts = await connection.QueryAsync<int>(checkSql, new { Id = id });
                    if (counts.Sum() > 0)
                        return (false, "Cannot delete Project because related Transactions or Accounts exist.");

                    // Soft delete
                    const string deleteSql = @"UPDATE [Account].[Projects]
                                       SET IsDeleted = 1, IsActive = 0
                                       WHERE ProjectID = @Id";

                    await connection.ExecuteAsync(deleteSql, new { Id = id });
                    return (true, "Project deleted successfully (soft delete).");
                }

                 
            }
            catch (Exception ex)
            {
                _logger.Error( "Error deleting Project ID: {Id}", ex);
                return (false, "Error deleting Project: " + ex.Message);
            }
        }

        public async Task<Project> GetProjectByIdAsync(int projectId)
        {
            string sql = @"SELECT ProjectID, OrganizationID, Name, Description, StartDate, EndDate, IsActive, IsDeleted
                       FROM [Account].[Projects]
                       WHERE ProjectID = @ProjectID AND IsDeleted = 0";

            using (var con = CreateConnection())
            return await con.QueryFirstOrDefaultAsync<Project>(sql, new { ProjectID = projectId });
        }

        public async Task<IEnumerable<Project>> GetActiveProjectsAsync()
        {
            using (var con = CreateConnection())
            {
                string sql = "SELECT ProjectID, Name, OrganizationID FROM [Account].[Projects] WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY Name";
                return await con.QueryAsync<Project>(sql);
            }
        }
        public async Task<IEnumerable<Project>> GetAllProjectAsync()
        {
            const string sql = @"
                        SELECT p.ProjectID, p.OrganizationID, p.Name, p.Description, 
                               p.StartDate, p.EndDate, p.IsActive, p.IsDeleted,
                               o.Name AS OrgName
                        FROM [Account].[Projects] p
                        INNER JOIN [Account].[Organizations] o 
                            ON p.OrganizationID = o.OrganizationID
                        WHERE p.IsDeleted = 0 AND p.IsActive = 1
                        ORDER BY p.Name";
            try
            {
                using (var connection = CreateConnection())
                    return await connection.QueryAsync<Project>(sql);
            }
            catch (Exception ex)
            {
                _logger.Error( "Error fetching all Projects",ex);
                throw;
            }
        }

        public async Task<IEnumerable<Project>> GetAllProjectByOrgIdAsync(int orgId)
        {
            var sql = "SELECT * FROM [Account].[Projects] WHERE OrganizationID = @OrganizationID AND IsDeleted = 0 AND IsActive = 1";
            try
            {
                using (var connection = CreateConnection())
                    return await connection.QueryAsync<Project>(sql, new { OrganizationID = orgId });
            }
            catch (Exception ex)
            {
                _logger.Error( "Error fetching Projects for OrganizationID: {OrgId}", ex);
                throw;
            }
        }


        #endregion



        #region Common 
        public async Task<List<AccountTreeViewModel>> GetAccountTreeAsync()
        {
            using (var connection = CreateConnection())
            {
                var sql = @"
                SELECT 
                    AccountTypeID,
                    AccountTypeName,
                    HeadID,
                    HeadName,
                    AccountID,
                    AccountName,
                    AccountCode
                FROM  [Account].[vw_AccountTreeView];";

                var data = await connection.QueryAsync<AccountTreeDto>(sql);

                var grouped = data
                    .GroupBy(t => new { t.AccountTypeID, t.AccountTypeName })
                    .Select(typeGroup => new AccountTreeViewModel
                    {
                        AccountTypeID = typeGroup.Key.AccountTypeID,
                        AccountTypeName = typeGroup.Key.AccountTypeName,
                        Heads = typeGroup
                            .GroupBy(h => new { h.HeadID, h.HeadName })
                            .Select(headGroup => new HeadViewModel
                            {
                                HeadID = headGroup.Key.HeadID,
                                HeadName = headGroup.Key.HeadName,
                                Accounts = headGroup
                                    .Select(a => new AccountViewModel
                                    {
                                        AccountID = a.AccountID,
                                        AccountName = a.AccountName,
                                        AccountCode = a.AccountCode
                                    }).ToList()
                            }).ToList()
                    }).ToList();

                return grouped;
            }
        }
       
        #endregion

    }
}
