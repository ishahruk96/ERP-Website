// ERP.Web/Controllers/Api/AccountApiController.cs
using ERP.Web.Filters;
using ERP.Common.Security;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Http;
using ERP.Common.Models;
using ERP.Service.Interfaces;
using ERP.Web.Handlers;
using log4net;
using System.Web.Mvc;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;
using System.Linq;

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/account")]
    [JwtAuthenticationWrite(ErpRoles.AccountingView, ErpRoles.AccountingManage)]
    public class AccountApiController : BaseApiController
    {
        private readonly IAccountService _accountService;

        public AccountApiController()
        {
            _accountService = Mvc.DependencyResolver.Current.GetService<IAccountService>();
        }

        public AccountApiController(IAccountService accountService, ILog logger)
        {
            _accountService = accountService;
            _logger = logger;
        }

        #region Account Type APIs

        [Http.HttpGet]
        [Http.Route("types")]
        public async Task<IHttpActionResult> GetAccountTypes()
        {
            try
            {
                var types = await _accountService.GetAllAccountTypeAsync();
                return SuccessResponse(types, "Account types retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching account types", ex);
                return ErrorResponse(ex, "Failed to retrieve account types");
            }
        }

        [Http.HttpGet]
        [Http.Route("types/{id:int}")]
        public async Task<IHttpActionResult> GetAccountTypeById(int id)
        {
            try
            {
                var type = await _accountService.GetAccountTypeByIdAsync(id);
                if (type == null)
                    return NotFoundResponse("Account type not found");

                return SuccessResponse(type, "Account type retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching account type {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve account type");
            }
        }

        [Http.HttpPost]
        [Http.Route("types")]
        public async Task<IHttpActionResult> CreateAccountType([Http.FromBody] AccountType model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (await _accountService.TypeNameExistsAsync(model.TypeName))
                {
                    return BadRequestResponse("Type name already exists");
                }

                await _accountService.AddAccountTypeAsync(model);
                return SuccessResponse(model, "Account type created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating account type", ex);
                return ErrorResponse(ex, "Failed to create account type");
            }
        }

        [Http.HttpPut]
        [Http.Route("types/{id:int}")]
        public async Task<IHttpActionResult> UpdateAccountType(int id, [Http.FromBody] AccountType model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.AccountTypeID)
                    return BadRequestResponse("ID mismatch");

                if (await _accountService.TypeNameExistsAsync(model.TypeName, id))
                {
                    return BadRequestResponse("Type name already exists");
                }

                await _accountService.UpdateAccountTypeAsync(model);
                return SuccessResponse(model, "Account type updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating account type {id}", ex);
                return ErrorResponse(ex, "Failed to update account type");
            }
        }

        [Http.HttpDelete]
        [Http.Route("types/{id:int}")]
        public async Task<IHttpActionResult> DeleteAccountType(int id)
        {
            try
            {
                var result = await _accountService.DeleteAccountTypeAsync(id);
                return SuccessResponse(new { Deleted = result.Success, Message = result.Message }, "Account type deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting account type {id}", ex);
                return ErrorResponse(ex, "Failed to delete account type");
            }
        }

        #endregion

        #region Account Head APIs

        [Http.HttpGet]
        [Http.Route("heads")]
        public async Task<IHttpActionResult> GetAccountHeads()
        {
            try
            {
                var heads = await _accountService.GetAllAccountHeadAsync();
                return SuccessResponse(heads, "Account heads retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching account heads", ex);
                return ErrorResponse(ex, "Failed to retrieve account heads");
            }
        }

        [Http.HttpGet]
        [Http.Route("heads/{id:int}")]
        public async Task<IHttpActionResult> GetAccountHeadById(int id)
        {
            try
            {
                var head = await _accountService.GetAccountHeadByIdAsync(id);
                if (head == null)
                    return NotFoundResponse("Account head not found");

                return SuccessResponse(head, "Account head retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching account head {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve account head");
            }
        }

        [Http.HttpGet]
        [Http.Route("heads/by-type/{typeId:int}")]
        public async Task<IHttpActionResult> GetHeadsByTypeId(int typeId)
        {
            try
            {
                var heads = await _accountService.GetAccountHeadsByTypeIdAsync(typeId);
                return SuccessResponse(heads, "Account heads retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching heads for type {typeId}", ex);
                return ErrorResponse(ex, "Failed to retrieve account heads");
            }
        }

        [Http.HttpPost]
        [Http.Route("heads")]
        public async Task<IHttpActionResult> CreateAccountHead([Http.FromBody] AccountHead model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var existingHead = await _accountService.GetAccountHeadByNameAndTypeAsync(model.HeadName, model.AccountTypeID);

                if (existingHead != null)
                {
                    if (existingHead.IsActive && !existingHead.IsDeleted)
                    {
                        return BadRequestResponse("This head already exists for the selected account type");
                    }

                    if (!existingHead.IsActive || existingHead.IsDeleted)
                    {
                        await _accountService.ReactivateAccountHeadAsync(existingHead.HeadID);
                        return SuccessResponse(existingHead, "Existing head reactivated successfully");
                    }
                }

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;
                model.IsActive = true;
                model.IsDeleted = false;

                await _accountService.AddAccountHeadAsync(model);
                return SuccessResponse(model, "Account head created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating account head", ex);
                return ErrorResponse(ex, "Failed to create account head");
            }
        }

        [Http.HttpPut]
        [Http.Route("heads/{id:int}")]
        public async Task<IHttpActionResult> UpdateAccountHead(int id, [Http.FromBody] AccountHead model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                var existingHead = await _accountService.GetAccountHeadByNameAndTypeAsync(model.HeadName, model.AccountTypeID);

                if (existingHead != null && existingHead.HeadID != id)
                {
                    return BadRequestResponse("This head already exists for the selected account type");
                }

                model.UpdatedBy = GetCurrentUserId();
                model.HeadID = id;
                model.UpdatedDate = DateTime.Now;
                model.IsActive = true;

                await _accountService.UpdateAccountHeadAsync(model);
                return SuccessResponse(model, "Account head updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating account head {id}", ex);
                return ErrorResponse(ex, "Failed to update account head");
            }
        }

        [Http.HttpDelete]
        [Http.Route("heads/{id:int}")]
        public async Task<IHttpActionResult> DeleteAccountHead(int id)
        {
            try
            {
                var updatedBy = GetCurrentUserId();
                var result = await _accountService.DeleteAccountHeadAsync(id, updatedBy);
                return SuccessResponse(new { Deleted = result.Success, Message = result.Message }, "Account head deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting account head {id}", ex);
                return ErrorResponse(ex, "Failed to delete account head");
            }
        }

        #endregion

        #region Account APIs

        [Http.HttpGet]
        [Http.Route("accounts")]
        public async Task<IHttpActionResult> GetAccounts()
        {
            try
            {
                var accounts = await _accountService.GetAllAccountAsync();
                return SuccessResponse(accounts, "Accounts retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching accounts", ex);
                return ErrorResponse(ex, "Failed to retrieve accounts");
            }
        }

        [Http.HttpGet]
        [Http.Route("accounts/{id:int}")]
        public async Task<IHttpActionResult> GetAccountById(int id)
        {
            try
            {
                var account = await _accountService.GetAccountByIdAsync(id);
                if (account == null)
                    return NotFoundResponse("Account not found");

                return SuccessResponse(account, "Account retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching account {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve account");
            }
        }

        [Http.HttpGet]
        [Http.Route("accounts/by-head/{headId:int}")]
        public async Task<IHttpActionResult> GetAccountsByHeadId(int headId)
        {
            try
            {
                var accounts = await _accountService.GetAccountByHeadIdAsync(headId);
                return SuccessResponse(accounts, "Accounts retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching accounts for head {headId}", ex);
                return ErrorResponse(ex, "Failed to retrieve accounts");
            }
        }

        [Http.HttpPost]
        [Http.Route("accounts")]
        public async Task<IHttpActionResult> CreateAccount([Http.FromBody] Account model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;
                model.IsActive = true;

                await _accountService.AddAccountAsync(model);
                return SuccessResponse(model, "Account created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating account", ex);
                return ErrorResponse(ex, "Failed to create account");
            }
        }

        [Http.HttpPut]
        [Http.Route("accounts/{id:int}")]
        public async Task<IHttpActionResult> UpdateAccount(int id, [Http.FromBody] Account model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.UpdatedBy = GetCurrentUserId();
                model.UpdatedDate = DateTime.Now;
                model.IsActive = true;

                await _accountService.UpdateAccountAsync(model);
                return SuccessResponse(model, "Account updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating account {id}", ex);
                return ErrorResponse(ex, "Failed to update account");
            }
        }

        [Http.HttpDelete]
        [Http.Route("accounts/{id:int}")]
        public async Task<IHttpActionResult> DeleteAccount(int id)
        {
            try
            {
                var updatedBy = GetCurrentUserId();
                var result = await _accountService.DeleteAccountAsync(id, updatedBy);
                return SuccessResponse(new { Deleted = result.Success, Message = result.Message }, "Account deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting account {id}", ex);
                return ErrorResponse(ex, "Failed to delete account");
            }
        }

        [Http.HttpGet]
        [Http.Route("account-tree")]
        public async Task<IHttpActionResult> GetAccountTree()
        {
            try
            {
                var accountTree = await _accountService.GetAccountTreeAsync();
                return SuccessResponse(accountTree, "Account tree retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching account tree", ex);
                return ErrorResponse(ex, "Failed to retrieve account tree");
            }
        }

        [Http.HttpGet]
        [Http.Route("generate-code")]
        public async Task<IHttpActionResult> GenerateAccountCode(int typeId, int headId)
        {
            try
            {
                var result = await _accountService.GenerateAccountCodeAsync(typeId, headId);
                if (result == null)
                    return BadRequestResponse("Invalid Type or Head ID");

                return SuccessResponse(new { AccountCode = result }, "Account code generated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating account code for type {typeId}, head {headId}", ex);
                return ErrorResponse(ex, "Failed to generate account code");
            }
        }

        #endregion

        #region Organization APIs

        [Http.HttpGet]
        [Http.Route("organizations")]
        public async Task<IHttpActionResult> GetOrganizations()
        {
            try
            {
                var orgs = await _accountService.GetAllOrganizationsAsync();
                return SuccessResponse(orgs, "Organizations retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching organizations", ex);
                return ErrorResponse(ex, "Failed to retrieve organizations");
            }
        }

        [Http.HttpGet]
        [Http.Route("organizations/{id:int}")]
        public async Task<IHttpActionResult> GetOrganizationById(int id)
        {
            try
            {
                var org = await _accountService.GetOrganizationByIdAsync(id);
                if (org == null)
                    return NotFoundResponse("Organization not found");

                return SuccessResponse(org, "Organization retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching organization {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve organization");
            }
        }

        [Http.HttpPost]
        [Http.Route("organizations")]
        public async Task<IHttpActionResult> CreateOrganization([Http.FromBody] Organization model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                model.IsActive = true;
                model.CreatedDate = DateTime.Now;

                await _accountService.CreateOrganizationAsync(model);
                return SuccessResponse(model, "Organization created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating organization", ex);
                return ErrorResponse(ex, "Failed to create organization");
            }
        }

        [Http.HttpPut]
        [Http.Route("organizations/{id:int}")]
        public async Task<IHttpActionResult> UpdateOrganization(int id, [Http.FromBody] Organization model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                await _accountService.UpdateOrganizationAsync(model);
                return SuccessResponse(model, "Organization updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating organization {id}", ex);
                return ErrorResponse(ex, "Failed to update organization");
            }
        }

        [Http.HttpDelete]
        [Http.Route("organizations/{id:int}")]
        public async Task<IHttpActionResult> DeleteOrganization(int id)
        {
            try
            {
                var (success, message) = await _accountService.DeleteOrganizationAsync(id);
                return SuccessResponse(new { Deleted = success, Message = message }, "Organization deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting organization {id}", ex);
                return ErrorResponse(ex, "Failed to delete organization");
            }
        }

        #endregion

        #region Project APIs

        [Http.HttpGet]
        [Http.Route("projects")]
        public async Task<IHttpActionResult> GetProjects()
        {
            try
            {
                var projects = await _accountService.GetAllProjectsAsync();
                return SuccessResponse(projects, "Projects retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching projects", ex);
                return ErrorResponse(ex, "Failed to retrieve projects");
            }
        }

        [Http.HttpGet]
        [Http.Route("projects/{id:int}")]
        public async Task<IHttpActionResult> GetProjectById(int id)
        {
            try
            {
                var project = await _accountService.GetProjectByProIdAsync(id);
                if (project == null)
                    return NotFoundResponse("Project not found");

                return SuccessResponse(project, "Project retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching project {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve project");
            }
        }

        [Http.HttpGet]
        [Http.Route("projects/by-org/{orgId:int}")]
        public async Task<IHttpActionResult> GetProjectsByOrgId(int orgId)
        {
            try
            {
                var projects = await _accountService.GetAllProjectByOrgIdAsync(orgId);
                return SuccessResponse(projects, "Projects retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching projects for org {orgId}", ex);
                return ErrorResponse(ex, "Failed to retrieve projects");
            }
        }

        [Http.HttpPost]
        [Http.Route("projects")]
        public async Task<IHttpActionResult> CreateProject([Http.FromBody] Project model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.IsActive = true;
                model.IsDeleted = false;

                await _accountService.CreateProjectAsync(model);
                return SuccessResponse(model, "Project created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating project", ex);
                return ErrorResponse(ex, "Failed to create project");
            }
        }

        [Http.HttpPut]
        [Http.Route("projects/{id:int}")]
        public async Task<IHttpActionResult> UpdateProject(int id, [Http.FromBody] Project model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                await _accountService.UpdateProjectAsync(model);
                return SuccessResponse(model, "Project updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating project {id}", ex);
                return ErrorResponse(ex, "Failed to update project");
            }
        }

        [Http.HttpDelete]
        [Http.Route("projects/{id:int}")]
        public async Task<IHttpActionResult> DeleteProject(int id)
        {
            try
            {
                var (success, message) = await _accountService.DeleteProjectAsync(id);
                return SuccessResponse(new { Deleted = success, Message = message }, "Project deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting project {id}", ex);
                return ErrorResponse(ex, "Failed to delete project");
            }
        }

        #endregion

        #region Utility APIs

        [Http.HttpGet]
        [Http.Route("types-with-balance")]
        public async Task<IHttpActionResult> GetAccountTypesWithBalance()
        {
            try
            {
                var allTypes = await _accountService.GetAllAccountTypeAsync();

                var debitTypes = allTypes
                    .Where(x => x.NormalBalance != null && x.NormalBalance.ToLower() == "d")
                    .ToList();

                var creditTypes = allTypes
                    .Where(x => x.NormalBalance != null && x.NormalBalance.ToLower() == "c")
                    .ToList();

                return SuccessResponse(new
                {
                    AllTypes = allTypes,
                    DebitTypes = debitTypes,
                    CreditTypes = creditTypes
                }, "Account types retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching account types with balance", ex);
                return ErrorResponse(ex, "Failed to retrieve account types");
            }
        }

        #endregion
    }
}