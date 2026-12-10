using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class PostingService : IPostingService
    {
        private readonly IAccountMappingRepository _mappingRepository;
        private readonly IAuditService _audit;

        public PostingService(IAccountMappingRepository mappingRepository, IAuditService audit)
        {
            _mappingRepository = mappingRepository;
            _audit = audit;
        }

        public Task<IEnumerable<AccountMapping>> GetMappingsAsync()
        {
            return _mappingRepository.GetAllAsync();
        }

        /// <summary>
        /// Saves a posting account. The account must exist, be active and have the account type the posting key
        /// requires (e.g. Salary Payable must be a Liability), so a wrong mapping can no longer reach the ledger.
        /// </summary>
        public async Task<bool> UpdateMappingAsync(string mappingKey, int? accountId, Guid? updatedBy)
        {
            if (string.IsNullOrWhiteSpace(mappingKey))
                throw new ArgumentException("Mapping key is required.");

            if (accountId.HasValue)
            {
                var mapping = (await _mappingRepository.GetAllAsync())
                    .FirstOrDefault(m => string.Equals(m.MappingKey, mappingKey, StringComparison.OrdinalIgnoreCase));
                if (mapping == null)
                    throw new InvalidOperationException($"Posting setup '{mappingKey}' does not exist.");

                var account = await _mappingRepository.GetAccountTypeAsync(accountId.Value);
                if (account == null)
                    throw new InvalidOperationException("The selected account does not exist.");
                if (!account.Value.IsActive)
                    throw new InvalidOperationException($"Account {account.Value.AccountName} is inactive.");
                if (!AccountMapping.AccountTypeMatches(mapping.RequiredAccountType, account.Value.TypeName))
                    throw new InvalidOperationException(
                        $"'{mapping.DisplayName}' needs an account of type {mapping.RequiredAccountType.Replace("|", " or ")}; " +
                        $"{account.Value.AccountName} is classified as '{account.Value.TypeName}'. " +
                        "Correct the account's head/type in the chart of accounts or choose another account.");
            }
            var before = (await _mappingRepository.GetAllAsync()).FirstOrDefault(m => m.MappingKey == mappingKey);
            var ok = await _mappingRepository.UpdateAsync(mappingKey, accountId, updatedBy);
            if (ok)
            {
                var after = (await _mappingRepository.GetAllAsync()).FirstOrDefault(m => m.MappingKey == mappingKey);
                await _audit.LogAsync(AuditModules.Accounting, "PostingMappingChanged", "AccountMapping", mappingKey,
                    $"Posting account '{before?.DisplayName}' changed from {before?.AccountCode ?? "(none)"} to {after?.AccountCode ?? "(none)"}",
                    new { before?.AccountID, before?.AccountCode, before?.AccountName }, new { after?.AccountID, after?.AccountCode, after?.AccountName });
            }
            return ok;
        }

        public async Task<int> ResolveAccountAsync(string mappingKey)
        {
            var mapping = await _mappingRepository.GetByKeyAsync(mappingKey);
            if (mapping == null)
                throw new InvalidOperationException($"Posting setup '{mappingKey}' does not exist. Run the database scripts in 'DataBase/New or Modify DB file'.");
            if (!mapping.AccountID.HasValue)
                throw new InvalidOperationException($"Posting account '{mapping.DisplayName}' is not configured. Set it in Account > Posting Setup.");
            var problem = mapping.ValidationMessage;
            if (problem != null)
                throw new InvalidOperationException($"Posting account '{mapping.DisplayName}' ({mapping.AccountCode} {mapping.AccountName}) can not be used: {problem}. Fix it in Account > Posting Setup.");
            return mapping.AccountID.Value;
        }

        /// <summary>Active accounts whose type is allowed for the posting key (e.g. Asset accounts for the salary payment account).</summary>
        public async Task<IEnumerable<AccountOption>> GetAccountsForKeyAsync(string mappingKey)
        {
            var mapping = (await _mappingRepository.GetAllAsync()).FirstOrDefault(m => m.MappingKey == mappingKey);
            var accounts = await _mappingRepository.GetActiveAccountsWithTypeAsync();
            return accounts.Where(a => AccountMapping.AccountTypeMatches(mapping?.RequiredAccountType, a.TypeName)).ToList();
        }

        /// <summary>Null when the account can be used for the posting key (exists, active, right type), else the reason.</summary>
        public async Task<string> ValidateAccountForKeyAsync(string mappingKey, int accountId)
        {
            var mapping = (await _mappingRepository.GetAllAsync()).FirstOrDefault(m => m.MappingKey == mappingKey);
            var account = await _mappingRepository.GetAccountTypeAsync(accountId);
            if (account == null) return "The selected account does not exist.";
            if (!account.Value.IsActive) return $"Account {account.Value.AccountName} is inactive.";
            if (mapping != null && !AccountMapping.AccountTypeMatches(mapping.RequiredAccountType, account.Value.TypeName))
                return $"{account.Value.AccountName} is a '{account.Value.TypeName}' account; {mapping.DisplayName} must be {mapping.RequiredAccountType.Replace("|", " or ")}.";
            return null;
        }

        /// <summary>Problems of the given posting keys (empty list = all usable).</summary>
        public async Task<List<string>> ValidateMappingsAsync(params string[] mappingKeys)
        {
            var all = (await _mappingRepository.GetAllAsync()).ToList();
            var problems = new List<string>();
            foreach (var key in mappingKeys)
            {
                var m = all.FirstOrDefault(x => x.MappingKey == key && x.IsActive);
                if (m == null) { problems.Add($"Posting setup '{key}' does not exist."); continue; }
                var msg = m.ValidationMessage;
                if (msg != null) problems.Add($"{m.DisplayName}: {msg}");
            }
            return problems;
        }

        public async Task<int?> TryResolveAccountAsync(string mappingKey)
        {
            var mapping = await _mappingRepository.GetByKeyAsync(mappingKey);
            return mapping?.AccountID;
        }

        public Task<int?> GetAccountForHeadAsync(int headId)
        {
            return _mappingRepository.GetFirstAccountIdByHeadAsync(headId);
        }

        public Task<(int OrganizationId, int ProjectId)> GetDefaultOrganizationProjectAsync()
        {
            return _mappingRepository.GetDefaultOrganizationProjectAsync();
        }
    }
}
