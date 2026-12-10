using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    /// <summary>
    /// Shared accounting integration used by Payroll and Sales: resolves the default posting
    /// accounts configured in Account > Posting Setup.
    /// </summary>
    public interface IPostingService
    {
        Task<IEnumerable<AccountMapping>> GetMappingsAsync();
        Task<bool> UpdateMappingAsync(string mappingKey, int? accountId, Guid? updatedBy);

        /// <summary>Returns the AccountID configured for a key or throws a clear message when it is not configured.</summary>
        Task<List<string>> ValidateMappingsAsync(params string[] mappingKeys);
        Task<string> ValidateAccountForKeyAsync(string mappingKey, int accountId);
        Task<IEnumerable<AccountOption>> GetAccountsForKeyAsync(string mappingKey);
        Task<int> ResolveAccountAsync(string mappingKey);

        /// <summary>Returns the configured AccountID or null.</summary>
        Task<int?> TryResolveAccountAsync(string mappingKey);

        Task<int?> GetAccountForHeadAsync(int headId);
        Task<(int OrganizationId, int ProjectId)> GetDefaultOrganizationProjectAsync();
    }
}
