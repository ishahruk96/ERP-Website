using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class AccountService : IAccountService
    {
        private readonly IAccountRepository _accountRepository;
        private readonly IAccountMappingRepository _accountRules;
        private readonly IAuditService _audit;

        public AccountService(IAccountRepository accountRepository, IAccountMappingRepository accountRules, IAuditService audit)
        {
            _accountRules = accountRules;
            _audit = audit;
            _accountRepository = accountRepository;
        }

        #region Account Type
        public async Task<IEnumerable<AccountType>> GetAllAccountTypeAsync()
        {
            return await _accountRepository.GetAllAccountTypeAsync();
        }

        public async Task<AccountType> GetAccountTypeByIdAsync(int id)
        {
            return await _accountRepository.GetAccountTypeByIdAsync(id);
        }

        public async Task<int> AddAccountTypeAsync(AccountType entity)
        {
            ValidateAccountType(entity);
            var id = await _accountRepository.AddAccountTypeAsync(entity);
            await _audit.LogAsync(AuditModules.Accounting, "AccountTypeCreated", "AccountType", id, $"Account type '{entity.TypeName}' ({entity.NormalBalance}) created", null, entity);
            return id;
        }

        public async Task<bool> UpdateAccountTypeAsync(AccountType entity)
        {
            ValidateAccountType(entity);
            var old = await _accountRepository.GetAccountTypeByIdAsync(entity.AccountTypeID);
            var ok = await _accountRepository.UpdateAccountTypeAsync(entity);
            if (ok)
                await _audit.LogAsync(AuditModules.Accounting, "AccountTypeUpdated", "AccountType", entity.AccountTypeID, $"Account type '{entity.TypeName}' updated", old, entity);
            return ok;
        }

        /// <summary>
        /// Normal balance must be D or C and must agree with the standard class the type name refers to
        /// (Asset / Expense = Debit, Liability / Equity / Revenue / Income = Credit).
        /// </summary>
        private static void ValidateAccountType(AccountType entity)
        {
            if (entity == null || string.IsNullOrWhiteSpace(entity.TypeName))
                throw new InvalidOperationException("Type name is required.");
            entity.TypeName = entity.TypeName.Trim();
            entity.NormalBalance = (entity.NormalBalance ?? "").Trim().ToUpperInvariant();
            if (entity.NormalBalance == "DEBIT") entity.NormalBalance = "D";
            if (entity.NormalBalance == "CREDIT") entity.NormalBalance = "C";
            if (entity.NormalBalance != "D" && entity.NormalBalance != "C")
                throw new InvalidOperationException("Normal balance must be D (debit) or C (credit).");

            var name = entity.TypeName.ToLowerInvariant();
            string expected = null;
            if (name.Contains("asset") || name.Contains("expense") || name.Contains("cost")) expected = "D";
            else if (name.Contains("liabilit") || name.Contains("equity") || name.Contains("capital") || name.Contains("revenue") || name.Contains("income")) expected = "C";
            if (expected != null && expected != entity.NormalBalance)
                throw new InvalidOperationException($"'{entity.TypeName}' accounts normally have a {(expected == "D" ? "debit" : "credit")} balance; normal balance {entity.NormalBalance} is not consistent.");
        }

        public async Task<(bool Success, string Message)> DeleteAccountTypeAsync(int id)
        {
            return await _accountRepository.DeleteAccountTypeAsync(id);
        }

        public async Task<bool> TypeNameExistsAsync(string typeName, int? excludeId = null)
        {
            return await _accountRepository.TypeNameExistsAsync(typeName, excludeId);
        }

        public async Task<AccountType> GetAccountTypeByHeadIdAsync(int headId)
        {
            return await _accountRepository.GetAccountTypeByHeadIdAsync(headId);
        }
        #endregion

        #region AccountHead
        public async Task<IEnumerable<AccountHead>> GetAllAccountHeadAsync()
        {
            return await _accountRepository.GetAllAccountHeadAsync();
        }

        public async Task<AccountHead> GetAccountHeadByIdAsync(int id)
        {
            return await _accountRepository.GetAccountHeadByIdAsync(id);
        }

        public async Task<int> AddAccountHeadAsync(AccountHead entity)
        {
            return await _accountRepository.AddAccountHeadAsync(entity);
        }

        public async Task<int> UpdateAccountHeadAsync(AccountHead entity)
        {
            return await _accountRepository.UpdateAccountHeadAsync(entity);
        }

        public async Task<(bool Success, string Message)> DeleteAccountHeadAsync(int id, Guid updatedBy)
        {
            return await _accountRepository.DeleteAccountHeadAsync(id, updatedBy);
        }

        public async Task<IEnumerable<AccountHead>> GetAccountHeadsByTypeIdAsync(int typeId)
        {
            return await _accountRepository.GetAccountHeadsByTypeIdAsync(typeId);
        }

        public async Task<AccountHead> GetAccountHeadByNameAndTypeAsync(string headName, int accountTypeId)
        {
            return await _accountRepository.GetAccountHeadByNameAndTypeAsync(headName, accountTypeId);
        }

        public async Task<int> ReactivateAccountHeadAsync(int headId)
        {
            return await _accountRepository.ReactivateAccountHeadAsync(headId);
        }
        #endregion

        #region Account
        public async Task<IEnumerable<Account>> GetAllAccountAsync()
        {
            return await _accountRepository.GetAllAccountAsync();
        }

        public async Task<Account> GetAccountByIdAsync(int id)
        {
            return await _accountRepository.GetAccountByIdAsync(id);
        }

        public async Task<int> AddAccountAsync(Account entity)
        {
            await ValidateAccountAsync(entity, 0);
            var result = await _accountRepository.AddAccountAsync(entity);
            await _audit.LogAsync(AuditModules.Accounting, "AccountCreated", "Account", entity.AccountCode, $"Account {entity.AccountCode} {entity.AccountName} created", null, entity);
            return result;
        }

        /// <summary>
        /// An account that already has postings may not be moved to a head of a different account type
        /// (that would silently re-classify posted amounts, e.g. an expense becoming revenue); create a new
        /// account and move the balance with a journal instead.
        /// </summary>
        public async Task<int> UpdateAccountAsync(Account entity)
        {
            await ValidateAccountAsync(entity, entity.AccountID);
            var old = await _accountRepository.GetAccountByIdAsync(entity.AccountID);
            if (old != null && entity.HeadID != 0 && entity.HeadID != old.HeadID)
            {
                var oldType = await _accountRules.GetHeadTypeIdAsync(old.HeadID);
                var newType = await _accountRules.GetHeadTypeIdAsync(entity.HeadID);
                if (oldType != newType && await _accountRules.CountJournalLinesAsync(entity.AccountID) > 0)
                    throw new InvalidOperationException(
                        $"Account {old.AccountCode} already has postings. Moving it to a head of another account type would re-classify posted amounts. " +
                        "Create a new account under the correct head and transfer the balance with a journal.");
            }
            var result = await _accountRepository.UpdateAccountAsync(entity);
            await _audit.LogAsync(AuditModules.Accounting, "AccountUpdated", "Account", entity.AccountID, $"Account {entity.AccountCode ?? old?.AccountCode} updated", old, entity);
            return result;
        }

        private async Task ValidateAccountAsync(Account entity, int accountId)
        {
            if (entity == null) throw new InvalidOperationException("Account data is missing.");
            if (accountId == 0 && string.IsNullOrWhiteSpace(entity.AccountName))
                throw new InvalidOperationException("Account name is required.");
            if (accountId == 0 && entity.HeadID <= 0)
                throw new InvalidOperationException("Select an account head.");
            if (!string.IsNullOrWhiteSpace(entity.AccountCode))
            {
                entity.AccountCode = entity.AccountCode.Trim();
                if (await _accountRules.AccountCodeExistsAsync(entity.AccountCode, accountId))
                    throw new InvalidOperationException($"Account code '{entity.AccountCode}' is already used by another account.");
            }
            else if (accountId == 0)
            {
                // no code entered: generate one the same way the form does (type + head prefix)
                var typeId = await _accountRules.GetHeadTypeIdAsync(entity.HeadID) ?? 0;
                entity.AccountCode = await _accountRepository.GenerateAccountCodeAsync(typeId, entity.HeadID);
            }
        }

        public async Task<(bool Success, string Message)> DeleteAccountAsync(int id, Guid updatedBy)
        {
            return await _accountRepository.DeleteAccountAsync(id, updatedBy);
        }

        public async Task<IEnumerable<Account>> GetAccountByHeadIdAsync(int id)
        {
            return await _accountRepository.GetAccountByHeadIdAsync(id);
        }

        public async Task<string> GenerateAccountCodeAsync(int typeId, int headId)
        {
            return await _accountRepository.GenerateAccountCodeAsync(typeId, headId);
        }
        #endregion

        #region Organization
        public async Task<IEnumerable<Organization>> GetAllOrganizationsAsync()
        {
            return await _accountRepository.GetAllOrganizationsAsync();
        }

        public async Task<Organization> GetOrganizationByIdAsync(int id)
        {
            return await _accountRepository.GetOrganizationByIdAsync(id);
        }

        public async Task<int> CreateOrganizationAsync(Organization model)
        {
            return await _accountRepository.CreateOrganizationAsync(model);
        }

        public async Task<bool> UpdateOrganizationAsync(Organization model)
        {
            return await _accountRepository.UpdateOrganizationAsync(model);
        }

        public async Task<(bool Success, string Message)> DeleteOrganizationAsync(int id)
        {
            return await _accountRepository.DeleteOrganizationAsync(id);
        }

        public async Task<IEnumerable<Organization>> GetAllOrganizationAsync()
        {
            return await _accountRepository.GetAllOrganizationAsync();
        }

        public async Task<Organization> GetOrgByIdAsync(int orgId)
        {
            return await _accountRepository.GetOrgByIdAsync(orgId);
        }
        #endregion

        #region Project
        public async Task<IEnumerable<Project>> GetAllProjectsAsync()
        {
            return await _accountRepository.GetAllProjectsAsync();
        }

        public async Task<Project> GetProjectByProIdAsync(int id)
        {
            return await _accountRepository.GetProjectByProIdAsync(id);
        }

        public async Task<int> CreateProjectAsync(Project model)
        {
            return await _accountRepository.CreateProjectAsync(model);
        }

        public async Task<bool> UpdateProjectAsync(Project model)
        {
            return await _accountRepository.UpdateProjectAsync(model);
        }

        public async Task<(bool Success, string Message)> DeleteProjectAsync(int id)
        {
            return await _accountRepository.DeleteProjectAsync(id);
        }

        public async Task<IEnumerable<Project>> GetAllProjectAsync()
        {
            return await _accountRepository.GetAllProjectAsync();
        }

        public async Task<IEnumerable<Project>> GetAllProjectByOrgIdAsync(int orgId)
        {
            return await _accountRepository.GetAllProjectByOrgIdAsync(orgId);
        }

        public async Task<Project> GetProjectByIdAsync(int projectId)
        {
            return await _accountRepository.GetProjectByIdAsync(projectId);
        } 
        public async Task<IEnumerable<Project>> GetActiveProjectsAsync()
        {
            return await _accountRepository.GetActiveProjectsAsync();
        }
        #endregion

        #region Common
        public async Task<List<AccountTreeViewModel>> GetAccountTreeAsync()
        {
            return await _accountRepository.GetAccountTreeAsync();
        }
        #endregion
    }
}