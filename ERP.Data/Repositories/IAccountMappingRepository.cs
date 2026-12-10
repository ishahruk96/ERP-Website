using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IAccountMappingRepository
    {
        Task<IEnumerable<AccountMapping>> GetAllAsync();
        Task<AccountMapping> GetByKeyAsync(string mappingKey);
        Task<bool> UpdateAsync(string mappingKey, int? accountId, Guid? updatedBy);
        Task<(string TypeName, bool IsActive, string AccountName)?> GetAccountTypeAsync(int accountId);
        Task<IEnumerable<AccountOption>> GetActiveAccountsWithTypeAsync();
        Task<bool> AccountCodeExistsAsync(string accountCode, int excludeAccountId);
        Task<int> CountJournalLinesAsync(int accountId);
        Task<int?> GetHeadTypeIdAsync(int headId);

        /// <summary>The account of a head when the head has exactly one active account (salary components point to heads); otherwise null.</summary>
        Task<int?> GetFirstAccountIdByHeadAsync(int headId);

        /// <summary>Default organization / project for postings that are not tied to a project (payroll).</summary>
        Task<(int OrganizationId, int ProjectId)> GetDefaultOrganizationProjectAsync();
    }
}
