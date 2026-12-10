using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface IAccountService
    {
        #region Account Type
        Task<IEnumerable<AccountType>> GetAllAccountTypeAsync();
        Task<AccountType> GetAccountTypeByIdAsync(int id);
        Task<int> AddAccountTypeAsync(AccountType entity);
        Task<bool> UpdateAccountTypeAsync(AccountType entity);
        Task<(bool Success, string Message)> DeleteAccountTypeAsync(int id);
        Task<bool> TypeNameExistsAsync(string typeName, int? excludeId = null);
        Task<AccountType> GetAccountTypeByHeadIdAsync(int headId);
        #endregion

        #region AccountHead
        Task<IEnumerable<AccountHead>> GetAllAccountHeadAsync();
        Task<AccountHead> GetAccountHeadByIdAsync(int id);
        Task<int> AddAccountHeadAsync(AccountHead entity);
        Task<int> UpdateAccountHeadAsync(AccountHead entity);
        Task<(bool Success, string Message)> DeleteAccountHeadAsync(int id, Guid updatedBy);
        Task<IEnumerable<AccountHead>> GetAccountHeadsByTypeIdAsync(int typeId);
        Task<AccountHead> GetAccountHeadByNameAndTypeAsync(string headName, int accountTypeId);
        Task<int> ReactivateAccountHeadAsync(int headId);
        #endregion

        #region Account
        Task<IEnumerable<Account>> GetAllAccountAsync();
        Task<Account> GetAccountByIdAsync(int id);
        Task<int> AddAccountAsync(Account entity);
        Task<int> UpdateAccountAsync(Account entity);
        Task<(bool Success, string Message)> DeleteAccountAsync(int id, Guid updatedBy);
        Task<IEnumerable<Account>> GetAccountByHeadIdAsync(int id);
        Task<string> GenerateAccountCodeAsync(int typeId, int headId);
        #endregion

        #region Organization
        Task<IEnumerable<Organization>> GetAllOrganizationsAsync();
        Task<Organization> GetOrganizationByIdAsync(int id);
        Task<int> CreateOrganizationAsync(Organization model);
        Task<bool> UpdateOrganizationAsync(Organization model);
        Task<(bool Success, string Message)> DeleteOrganizationAsync(int id);
        Task<IEnumerable<Organization>> GetAllOrganizationAsync();
        Task<Organization> GetOrgByIdAsync(int orgId);
        #endregion

        #region Project
        Task<IEnumerable<Project>> GetAllProjectsAsync();
        Task<Project> GetProjectByProIdAsync(int id);
        Task<int> CreateProjectAsync(Project model);
        Task<bool> UpdateProjectAsync(Project model);
        Task<(bool Success, string Message)> DeleteProjectAsync(int id);
        Task<IEnumerable<Project>> GetAllProjectAsync();
        Task<IEnumerable<Project>> GetAllProjectByOrgIdAsync(int orgId);
        Task<Project> GetProjectByIdAsync(int projectId);

        //Task<IEnumerable<Organization>> GetAllOrganizationsAsync();
        //Task<IEnumerable<Project>> GetAllProjectsAsync();
        //Task<Project> GetProjectByIdAsync(int id);
        // Add this method
        Task<IEnumerable<Project>> GetActiveProjectsAsync();
        #endregion

        Task<List<AccountTreeViewModel>> GetAccountTreeAsync();
    }
}