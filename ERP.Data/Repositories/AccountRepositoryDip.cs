using ERP.Common.Models;
using Dapper;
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
    public class AccountRepositorydpi 
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountRepository));

        public AccountRepositorydpi()
        {
        }

        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }

        #region Account Type
        // আপনার existing Account Type methods এখানে থাকবে
        // তারা unchanged থাকবে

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
                _logger.Error("Error checking duplicate AccountType name: {TypeName}", ex);
                throw;
            }
        }
        #endregion

        #region Account Head - Missing Methods Implemented

        public async Task<IEnumerable<AccountHead>> GetAccountHeadsByTypeIdAsync(int typeId)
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
        INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
        WHERE h.AccountTypeID = @TypeId AND h.IsDeleted = 0 AND h.IsActive = 1
        ORDER BY h.HeadName";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryAsync<AccountHead>(sql, new { TypeId = typeId });
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountHeads by Type ID {typeId}: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<AccountHead> GetAccountHeadByNameAndTypeAsync(string headName, int accountTypeId)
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
        INNER JOIN [Account].[AccountTypes] t ON h.AccountTypeID = t.AccountTypeID
        WHERE h.HeadName = @HeadName AND h.AccountTypeID = @AccountTypeId AND h.IsDeleted = 0";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryFirstOrDefaultAsync<AccountHead>(sql,
                        new { HeadName = headName, AccountTypeId = accountTypeId });
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountHead by Name and Type: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<int> ReactivateAccountHeadAsync(int headId)
        {
            const string sql = @"
        UPDATE [Account].[AccountHeads]
        SET IsActive = 1, IsDeleted = 0, UpdatedDate = GETDATE()
        WHERE HeadID = @HeadId";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    var rowsAffected = await connection.ExecuteAsync(sql, new { HeadId = headId });

                    if (rowsAffected > 0)
                    {
                        _logger.Info($"AccountHead reactivated successfully. ID: {headId}");
                    }

                    return rowsAffected;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error reactivating AccountHead ID: {headId}. Message: {ex.Message}", ex);
                throw;
            }
        }

        // আপনার existing Account Head methods এখানে থাকবে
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
        #endregion

        #region Account - Missing Methods Implemented

        public async Task<(bool Success, string Message)> DeleteAccountAsync(int id, Guid updatedBy)
        {
            const string checkSql = @"
        SELECT COUNT(*) FROM [Account].[Transactions] 
        WHERE AccountID = @Id AND IsDeleted = 0";

            const string deleteSql = @"
        UPDATE [Account].[Accounts]
        SET IsActive = 0, IsDeleted = 1, UpdatedBy = @UpdatedBy, UpdatedDate = GETDATE()
        WHERE AccountID = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    // Check if any transactions exist for this account
                    int count = await connection.ExecuteScalarAsync<int>(checkSql, new { Id = id });
                    if (count > 0)
                    {
                        _logger.Warn($"Cannot delete Account {id}, linked transactions exist.");
                        return (false, "Cannot delete this Account because related transactions exist.");
                    }

                    // Soft delete the account
                    int rows = await connection.ExecuteAsync(deleteSql, new { Id = id, UpdatedBy = updatedBy });
                    if (rows > 0)
                    {
                        _logger.Info($"Account soft deleted. ID: {id}");
                        return (true, "Account deleted successfully.");
                    }

                    return (false, "No Account found with the given ID.");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Account ID {id}: {ex.Message}", ex);
                return (false, "An error occurred while deleting the account.");
            }
        }

        public async Task<IEnumerable<Account>> GetAccountByHeadIdAsync(int headId)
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
        WHERE a.HeadID = @HeadId AND a.IsDeleted = 0 AND a.IsActive = 1
        ORDER BY a.AccountName";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    return await connection.QueryAsync<Account>(sql, new { HeadId = headId });
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Accounts by Head ID {headId}: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<string> GenerateAccountCodeAsync(int typeId, int headId)
        {
            const string sql = @"
        SELECT 
            t.AccountTypeID,
            h.HeadID,
            COUNT(a.AccountID) AS AccountCount
        FROM [Account].[AccountTypes] t
        INNER JOIN [Account].[AccountHeads] h ON t.AccountTypeID = h.AccountTypeID
        LEFT JOIN [Account].[Accounts] a ON h.HeadID = a.HeadID AND a.IsDeleted = 0
        WHERE t.AccountTypeID = @TypeId AND h.HeadID = @HeadId
        GROUP BY t.AccountTypeID, h.HeadID";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();

                    var result = await connection.QueryFirstOrDefaultAsync(sql,
                        new { TypeId = typeId, HeadId = headId });

                    if (result != null)
                    {
                        int accountCount = result.AccountCount;
                        // Format: TypeID-HeadID-Sequence (e.g., 1-5-001)
                        return $"{typeId:00}-{headId:00}-{(accountCount + 1):000}";
                    }

                    return $"{typeId:00}-{headId:00}-001";
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating Account Code for Type {typeId}, Head {headId}: {ex.Message}", ex);
                return $"{typeId:00}-{headId:00}-001"; // Default fallback
            }
        }

        // আপনার existing Account methods এখানে থাকবে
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
            a.*, h.HeadName, t.TypeName, 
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
        #endregion

        // আপনার existing Organization, Project, এবং Common methods এখানে থাকবে
        // তারা unchanged থাকবে

        #region ORGANIZATION
        // আপনার existing Organization methods...
        #endregion

        #region PROJECT
        // আপনার existing Project methods...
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