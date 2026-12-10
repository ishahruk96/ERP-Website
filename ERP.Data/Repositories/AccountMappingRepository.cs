using Dapper;
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public class AccountMappingRepository : IAccountMappingRepository
    {
        private SqlConnection CreateConnection()
        {
            return new SqlConnection(ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString);
        }

        private const string SelectSql = @"
            SELECT m.MappingID, m.MappingKey, m.ModuleName, m.DisplayName, m.Description, m.AccountID, m.IsActive,
                   m.UpdatedDate, m.UpdatedBy, a.AccountName, a.AccountCode, m.RequiredAccountType,
                   t.TypeName AS AccountTypeName,
                   CAST(CASE WHEN a.AccountID IS NOT NULL AND a.IsActive = 1 THEN 1 ELSE 0 END AS BIT) AS AccountIsActive
            FROM [Account].[AccountMappings] m
            LEFT JOIN [Account].[Accounts] a ON a.AccountID = m.AccountID AND a.IsDeleted = 0
            LEFT JOIN [Account].[AccountHeads] h ON h.HeadID = a.HeadID
            LEFT JOIN [Account].[AccountTypes] t ON t.AccountTypeID = h.AccountTypeID";

        public async Task<IEnumerable<AccountMapping>> GetAllAsync()
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<AccountMapping>(SelectSql + " ORDER BY m.ModuleName, m.MappingID");
        }

        public async Task<AccountMapping> GetByKeyAsync(string mappingKey)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<AccountMapping>(SelectSql + " WHERE m.MappingKey = @mappingKey AND m.IsActive = 1", new { mappingKey });
        }

        public async Task<bool> UpdateAsync(string mappingKey, int? accountId, Guid? updatedBy)
        {
            using (var con = CreateConnection())
            {
                var rows = await con.ExecuteAsync(@"
                    UPDATE [Account].[AccountMappings]
                    SET AccountID = @accountId, UpdatedDate = SYSUTCDATETIME(), UpdatedBy = @updatedBy
                    WHERE MappingKey = @mappingKey", new { mappingKey, accountId, updatedBy });
                return rows > 0;
            }
        }

        public async Task<IEnumerable<AccountOption>> GetActiveAccountsWithTypeAsync()
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<AccountOption>(@"
                    SELECT a.AccountID, a.AccountCode, a.AccountName, t.TypeName, h.HeadName
                    FROM [Account].[Accounts] a
                    INNER JOIN [Account].[AccountHeads] h ON h.HeadID = a.HeadID
                    INNER JOIN [Account].[AccountTypes] t ON t.AccountTypeID = h.AccountTypeID
                    WHERE a.IsActive = 1 AND a.IsDeleted = 0
                    ORDER BY a.AccountCode");
        }

        /// <summary>True when another (not deleted) account already uses the code.</summary>
        public async Task<bool> AccountCodeExistsAsync(string accountCode, int excludeAccountId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM [Account].[Accounts]
                    WHERE IsDeleted = 0 AND LTRIM(RTRIM(AccountCode)) = LTRIM(RTRIM(@accountCode)) AND AccountID <> @excludeAccountId",
                    new { accountCode, excludeAccountId }) > 0;
        }

        /// <summary>Number of journal lines posted to an account (any status except deleted).</summary>
        public async Task<int> CountJournalLinesAsync(int accountId)
        {
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<int>(@"
                    SELECT COUNT(*) FROM [Account].[TransactionDetails] d
                    INNER JOIN [Account].[Transactions] t ON t.TransactionID = d.TransactionID
                    WHERE d.AccountID = @accountId AND d.IsDeleted = 0 AND t.IsDeleted = 0", new { accountId });
        }

        /// <summary>Account type id of an account head.</summary>
        public async Task<int?> GetHeadTypeIdAsync(int headId)
        {
            using (var con = CreateConnection())
                return await con.QueryFirstOrDefaultAsync<int?>("SELECT AccountTypeID FROM [Account].[AccountHeads] WHERE HeadID = @headId", new { headId });
        }

        /// <summary>Type name and active flag of an account (null when it does not exist / is deleted).</summary>
        public async Task<(string TypeName, bool IsActive, string AccountName)?> GetAccountTypeAsync(int accountId)
        {
            using (var con = CreateConnection())
            {
                var row = await con.QueryFirstOrDefaultAsync<(string, bool, string)?>(@"
                    SELECT t.TypeName, a.IsActive, a.AccountCode + ' - ' + a.AccountName
                    FROM [Account].[Accounts] a
                    INNER JOIN [Account].[AccountHeads] h ON h.HeadID = a.HeadID
                    INNER JOIN [Account].[AccountTypes] t ON t.AccountTypeID = h.AccountTypeID
                    WHERE a.AccountID = @accountId AND a.IsDeleted = 0", new { accountId });
                return row;
            }
        }

        public async Task<int?> GetFirstAccountIdByHeadAsync(int headId)
        {
            using (var con = CreateConnection())
                // Only an unambiguous head (exactly one active account) is used; otherwise the caller falls back to
                // the configured posting account instead of picking an arbitrary account of the head.
                return await con.QueryFirstOrDefaultAsync<int?>(@"
                    SELECT CASE WHEN COUNT(*) = 1 THEN MIN(AccountID) END FROM [Account].[Accounts]
                    WHERE HeadID = @headId AND IsActive = 1 AND IsDeleted = 0", new { headId });
        }

        public async Task<(int OrganizationId, int ProjectId)> GetDefaultOrganizationProjectAsync()
        {
            using (var con = CreateConnection())
            {
                var row = await con.QueryFirstOrDefaultAsync<(int, int)>(@"
                    SELECT TOP 1 p.OrganizationID, p.ProjectID
                    FROM [Account].[Projects] p
                    INNER JOIN [Account].[Organizations] o ON o.OrganizationID = p.OrganizationID
                    WHERE p.IsActive = 1 AND p.IsDeleted = 0 AND o.IsActive = 1 AND o.IsDeleted = 0
                    ORDER BY p.ProjectID");
                if (row.Item1 == 0)
                    throw new InvalidOperationException("No active organization / project found. Create one under Account > Organization / Project first.");
                return row;
            }
        }
    }
}
