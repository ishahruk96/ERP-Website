using ERP.Web.Filters;
using ERP.Common.Security;
using ERP.Common.Models;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>Chart of accounts, organizations, projects, posting setup. Phase 3: view = AccountingView, changes = AccountingManage.</summary>
    [CustomAuthorize(ErpRoles.AccountingView)]
    [WriteAuthorize(ErpRoles.AccountingManage)]
    public class AccountController : BaseController
    {
        private readonly IAccountService _accountService;
        private readonly IPostingService _postingService;
        private readonly ILog _logger;

        public AccountController(IAccountService accountService, IPostingService postingService, ILog logger)
        {
            _accountService = accountService;
            _postingService = postingService;
            _logger = logger;
        }

        #region Posting Setup (default accounts used by Payroll / Sales automatic journals)

        [HttpGet]
        public ActionResult PostingSetup()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetPostingMappings()
        {
            try
            {
                var data = await _postingService.GetMappingsAsync();
                return Json(new { success = true, data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading posting setup", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.PostingSetup)]
        public async Task<JsonResult> SavePostingMapping(string mappingKey, int? accountId)
        {
            try
            {
                var ok = await _postingService.UpdateMappingAsync(mappingKey, accountId, GetCurrentUserId());
                return Json(new { success = ok, message = ok ? "Posting account saved." : "Mapping not found." });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error saving posting mapping {mappingKey}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        // Parameterless constructor for dependency injection
        //public AccountController() : this(
        //    DependencyResolver.Current.GetService<IAccountService>(),
        //    LogManager.GetLogger(typeof(AccountController))
        //)
        //{
        //}

        public ActionResult Index()
        {
            return RedirectToAction(nameof(List));
        }

        #region Account Type

        [HttpGet]
        public async Task<ActionResult> TypeList()
        {
            try
            {
                var types = await _accountService.GetAllAccountTypeAsync();
                return View(types);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading Account Type list", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account types.";
                return View(new List<AccountType>());
            }
        }

        [HttpGet]
        public ActionResult TypeCreate()
        {
            return View();
        }

        [HttpGet]
        public async Task<ActionResult> TypeDetails(int id)
        {
            try
            {
                var type = await _accountService.GetAccountTypeByIdAsync(id);
                if (type == null)
                {
                    TempData["ErrorMessage"] = "Account Type not found.";
                    return RedirectToAction(nameof(TypeList));
                }
                return View(type);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Account Type details for ID: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account type details.";
                return RedirectToAction(nameof(TypeList));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> TypeCreate(AccountType model)
        {
            try
            {
                if (await _accountService.TypeNameExistsAsync(model.TypeName))
                {
                    ModelState.AddModelError("TypeName", "Type name already exists.");
                    return View(model);
                }

                if (ModelState.IsValid)
                {

                    await _accountService.AddAccountTypeAsync(model);
                    TempData["SuccessMessage"] = "Account Type created successfully.";
                    return RedirectToAction(nameof(TypeList));
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating Account Type", ex);
                TempData["ErrorMessage"] = ex is InvalidOperationException ? ex.Message : "An error occurred while creating account type.";
                return View(model);
            }
        }

        [HttpGet]
        public async Task<ActionResult> TypeEdit(int id)
        {
            try
            {
                var type = await _accountService.GetAccountTypeByIdAsync(id);
                if (type == null)
                {
                    TempData["ErrorMessage"] = "Account Type not found.";
                    return RedirectToAction(nameof(TypeList));
                }
                return View(type);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading Account Type for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account type.";
                return RedirectToAction(nameof(TypeList));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> TypeEdit(int id, AccountType model)
        {
            try
            {
                if (id != model.AccountTypeID)
                {
                    TempData["ErrorMessage"] = "Invalid request.";
                    return RedirectToAction(nameof(TypeList));
                }

                if (await _accountService.TypeNameExistsAsync(model.TypeName, id))
                {
                    ModelState.AddModelError("TypeName", "Type name already exists.");
                    return View(model);
                }

                if (ModelState.IsValid)
                {
                    await _accountService.UpdateAccountTypeAsync(model);
                    TempData["SuccessMessage"] = "Account Type updated successfully.";
                    return RedirectToAction(nameof(TypeList));
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Account Type: {id}", ex);
                TempData["ErrorMessage"] = ex is InvalidOperationException ? ex.Message : "An error occurred while updating account type.";
                return View(model);
            }
        }

        #endregion

        #region Account Head

        [HttpGet]
        public async Task<ActionResult> HeadList()
        {
            try
            {
                var types = await _accountService.GetAllAccountHeadAsync();
                return View(types);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading Account Head list", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account heads.";
                return View(new List<AccountHead>());
            }
        }

        [HttpGet]
        public async Task<ActionResult> HeadDetails(int id)
        {
            try
            {
                var head = await _accountService.GetAccountHeadByIdAsync(id);
                if (head == null)
                {
                    TempData["ErrorMessage"] = "Account Head not found.";
                    return RedirectToAction(nameof(HeadList));
                }
                return View(head);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Account Head details for ID: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account head details.";
                return RedirectToAction(nameof(HeadList));
            }
        }

        [HttpGet]
        public ActionResult HeadCreate()
        {
            return View();
        }

        [HttpPost]
        //[ValidateAntiForgeryToken]
        public async Task<ActionResult> HeadCreate(AccountHead model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return View(model);

                var existingHead = await _accountService.GetAccountHeadByNameAndTypeAsync(model.HeadName, model.AccountTypeID);

                if (existingHead != null)
                {
                    if (existingHead.IsActive && !existingHead.IsDeleted)
                    {
                        ViewBag.ErrorMessage = "This head already exists for the selected account type.";
                        return View(model);
                    }

                    if (!existingHead.IsActive || existingHead.IsDeleted)
                    {
                        await _accountService.ReactivateAccountHeadAsync(existingHead.HeadID);
                        ViewBag.SuccessMessage = "Existing head reactivated successfully.";
                        return View(model);
                    }
                }

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;
                model.IsActive = true;
                model.IsDeleted = false;

                await _accountService.AddAccountHeadAsync(model);
                ViewBag.SuccessMessage = "Account head created successfully.";
                return View(new AccountHead());
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating Account Head", ex);
                ViewBag.ErrorMessage = "An error occurred while creating the head. Please try again.";
                return View(model);
            }
        }

        [HttpGet]
        public async Task<ActionResult> HeadEdit(int id)
        {
            try
            {
                var head = await _accountService.GetAccountHeadByIdAsync(id);
                if (head == null)
                {
                    TempData["ErrorMessage"] = "Account Head not found.";
                    return RedirectToAction(nameof(HeadList));
                }
                return View(head);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading Account Head for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account head.";
                return RedirectToAction(nameof(HeadList));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> HeadEdit(int id, AccountHead model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return View(model);

                var existingHead = await _accountService.GetAccountHeadByNameAndTypeAsync(model.HeadName, model.AccountTypeID);

                if (existingHead != null && existingHead.HeadID != id)
                {
                    ViewBag.ErrorMessage = "This head already exists for the selected account type.";
                    return View(model);
                }

                model.UpdatedBy = GetCurrentUserId();
                model.HeadID = id;
                model.UpdatedDate = DateTime.Now;
                model.IsActive = true;
                await _accountService.UpdateAccountHeadAsync(model);

                TempData["SuccessMessage"] = "Account Head updated successfully.";
                return RedirectToAction("HeadList");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Account Head: {id}", ex);
                ViewBag.ErrorMessage = "An error occurred while updating account head.";
                return View(model);
            }
        }

        #endregion

        #region Account

        [HttpGet]
        public async Task<ActionResult> List()
        {
            try
            {
                var data = await _accountService.GetAllAccountAsync();
                return View(data);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading Account list", ex);
                TempData["ErrorMessage"] = "An error occurred while loading accounts.";
                return View(new List<Account>());
            }
        }

        [HttpGet]
        public async Task<ActionResult> Details(int id)
        {
            try
            {
                var item = await _accountService.GetAccountByIdAsync(id);
                if (item == null)
                {
                    TempData["Error"] = "Account not found.";
                    return RedirectToAction("List");
                }
                return View(item);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Account details for ID: {id}", ex);
                TempData["Error"] = "An unexpected error occurred while loading account details.";
                return RedirectToAction("List");
            }
        }

        [HttpGet]
        public ActionResult Create()
        {
            return View();
        }

        [HttpPost]
       // [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(Account model)
        {
            try
            {
                ModelState.Remove("AccountID");

                if (!ModelState.IsValid)
                    return View(model);

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;
                model.IsActive = true;
                await _accountService.AddAccountAsync(model);
                TempData["SuccessMessage"] = "Account created successfully.";
                return RedirectToAction("List");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating Account", ex);
                TempData["ErrorMessage"] = ex is InvalidOperationException ? ex.Message : "An error occurred while creating account.";
                return View(model);
            }
        }

        [HttpGet]
        public async Task<ActionResult> Edit(int id)
        {
            try
            {
                var data = await _accountService.GetAccountByIdAsync(id);
                if (data == null)
                {
                    TempData["ErrorMessage"] = "Account not found.";
                    return RedirectToAction("List");
                }
                return View(data);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading Account for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading account.";
                return RedirectToAction("List");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(int id, Account model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return View(model);

                model.UpdatedBy = GetCurrentUserId(); 
                model.UpdatedDate = DateTime.Now;
                model.IsActive = true;
                await _accountService.UpdateAccountAsync(model);
                TempData["SuccessMessage"] = "Account updated successfully.";
                return RedirectToAction("list");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Account: {id}", ex);
                TempData["ErrorMessage"] = ex is InvalidOperationException ? ex.Message : "An error occurred while updating account.";
                return View(model);
            }
        }

        [HttpPost]
        public async Task<JsonResult> Delete(int id)
        {
            try
            {
                Guid updateBy = GetCurrentUserId();
                var result = await _accountService.DeleteAccountAsync(id, updateBy);
                return Json(new { Message = result.Message, Success = result.Success });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Account: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false });
            }
        }

        #endregion

        #region API Methods

        [HttpGet]
        public async Task<JsonResult> GetAllType()
        {
            try
            {
                var data = await _accountService.GetAllAccountTypeAsync();
                return Json(new { Data = data, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching AccountTypes", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetByTypeId(int id)
        {
            try
            {
                var item = await _accountService.GetAccountTypeByIdAsync(id);
                if (item == null)
                    return Json(new { Message = "Not found", Success = false }, JsonRequestBehavior.AllowGet);

                return Json(new { Data = item, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountType: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteHead(int id)
        {
            try
            {
                Guid updatedBy = GetCurrentUserId();
                var result = await _accountService.DeleteAccountHeadAsync(id, updatedBy);
                return Json(new { Message = result.Message, Success = result.Success });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting AccountHead: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteType(int id)
        {
            try
            {
                var result = await _accountService.DeleteAccountTypeAsync(id);
                return Json(new { Message = result.Message, Success = result.Success, id });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting AccountType: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAccountTree()
        {
            try
            {
                var accountTree = await _accountService.GetAccountTreeAsync();
                return Json(new { AccountTree = accountTree, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching Account Tree", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetTypes()
        {
            var data = await _accountService.GetAllAccountTypeAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetHeads()
        {
            var data = await _accountService.GetAllAccountHeadAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetAllHeadByTypeId(int id)
        {
            try
            {
                var data = await _accountService.GetAccountHeadsByTypeIdAsync(id);
                return Json(new { Data = data, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountHeads for Type: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetTypeByHeadId(int id)
        {
            try
            {
                var item = await _accountService.GetAccountTypeByHeadIdAsync(id);
                if (item == null)
                    return Json(new { Message = "Not found", Success = false }, JsonRequestBehavior.AllowGet);

                return Json(new { Data = item, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching AccountType for Head: {id}", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAllProjects()
        {
            var data = await _accountService.GetAllProjectAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetAllOrganizations()
        {
            var data = await _accountService.GetAllOrganizationAsync();
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetProjectsByOrgid(int id)
        {
            var data = await _accountService.GetAllProjectByOrgIdAsync(id);
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetAccountByHeadId(int id)
        {
            var data = await _accountService.GetAccountByHeadIdAsync(id);
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<JsonResult> GetAllAccount()
        {
            try
            {
                var data = await _accountService.GetAllAccountAsync();
                return Json(new { Data = data, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching Accounts", ex);
                return Json(new { Message = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GenarateAccountCode(int typeId, int headId)
        {
            try
            {
                var result = await _accountService.GenerateAccountCodeAsync(typeId, headId);
                if (result == null)
                    return Json(new { message = "Invalid Type or Head ID", Success = false }, JsonRequestBehavior.AllowGet);

                return Json(new { AccountCode = result, Success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating Account Code for Type: {typeId}, Head: {headId}", ex);
                return Json(new { error = ERP.Web.Filters.SafeError.Message(ex), Success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAccountTypes()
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

                return Json(new
                {
                    Success = true,
                    AllTypes = allTypes,
                    debitTypes,
                    creditTypes
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching Account Types for grouping", ex);
                return Json(new { Success = false, Message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion

        #region Organization

        [HttpGet]
        public async Task<ActionResult> OrgList()
        {
            try
            {
                var list = await _accountService.GetAllOrganizationsAsync();
                return View(list);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading Organization list", ex);
                TempData["ErrorMessage"] = "An error occurred while loading organizations.";
                return View(new List<Organization>());
            }
        }

        [HttpGet]
        public async Task<ActionResult> OrgDetails(int id)
        {
            try
            {
                var org = await _accountService.GetOrganizationByIdAsync(id);
                if (org == null)
                {
                    TempData["ErrorMessage"] = "Organization not found.";
                    return RedirectToAction(nameof(OrgList));
                }
                return View(org);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Organization details: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading organization details.";
                return RedirectToAction(nameof(OrgList));
            }
        }

        [HttpGet]
        public ActionResult OrgCreate()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> OrgCreate(Organization org)
        {
            try
            {
                if (!ModelState.IsValid)
                    return View(org);

                org.CreatedBy = GetCurrentUserId();
                org.IsActive = true;
                org.CreatedDate = DateTime.Now; 
                await _accountService.CreateOrganizationAsync(org);
                TempData["SuccessMessage"] = "Organization created successfully.";
                return RedirectToAction(nameof(OrgList));
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating Organization", ex);
                TempData["ErrorMessage"] = "An error occurred while creating organization.";
                return View(org);
            }
        }

        [HttpGet]
        public async Task<ActionResult> OrgEdit(int id)
        {
            try
            {
                var org = await _accountService.GetOrganizationByIdAsync(id);
                if (org == null)
                {
                    TempData["ErrorMessage"] = "Organization not found.";
                    return RedirectToAction(nameof(OrgList));
                }
                return View(org);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading Organization for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading organization.";
                return RedirectToAction(nameof(OrgList));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> OrgEdit(Organization org)
        {
            try
            {
                if (!ModelState.IsValid)
                    return View(org);

                await _accountService.UpdateOrganizationAsync(org);
                TempData["SuccessMessage"] = "Organization updated successfully.";
                return RedirectToAction(nameof(OrgList));
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Organization: {org.OrganizationID}", ex);
                TempData["ErrorMessage"] = "An error occurred while updating organization.";
                return View(org);
            }
        }

        [HttpDelete]
        public async Task<JsonResult> OrgDelete(int id)
        {
            try
            {
                var (success, message) = await _accountService.DeleteOrganizationAsync(id);
                return Json(new { success, message });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Organization: {id}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion

        #region Project

        [HttpGet]
        public async Task<ActionResult> ProjectList()
        {
            try
            {
                var list = await _accountService.GetAllProjectsAsync();
                return View(list);
            }
            catch (Exception ex)
            {
                _logger.Error("Error loading Project list", ex);
                TempData["ErrorMessage"] = "An error occurred while loading projects.";
                return View(new List<Project>());
            }
        }

        [HttpGet]
        public async Task<ActionResult> ProjectDetails(int id)
        {
            try
            {
                var proj = await _accountService.GetProjectByProIdAsync(id);
                if (proj == null)
                {
                    TempData["ErrorMessage"] = "Project not found.";
                    return RedirectToAction(nameof(ProjectList));
                }
                return View(proj);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching Project details: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading project details.";
                return RedirectToAction(nameof(ProjectList));
            }
        }

        [HttpGet]
        public async Task<ActionResult> ProjectCreate()
        {
            ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
            return View(new Project());
        }

        [HttpPost]
        //[ValidateAntiForgeryToken]
        public async Task<ActionResult> ProjectCreate(Project project)
        {
            try
            {
                ModelState.Remove("Organization.Name");
                if (!ModelState.IsValid)
                {
                    ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
                    return View(project);
                }

                project.IsActive = true;
                project.IsDeleted = false;
                await _accountService.CreateProjectAsync(project);
                TempData["SuccessMessage"] = "Project created successfully.";
                return RedirectToAction(nameof(ProjectList));
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating Project", ex);
                TempData["ErrorMessage"] = "An error occurred while creating project.";
                ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
                return View(project);
            }
        }

        [HttpGet]
        public async Task<ActionResult> ProjectEdit(int id)
        {
            try
            {
                var project = await _accountService.GetProjectByProIdAsync(id);
                if (project == null)
                {
                    TempData["ErrorMessage"] = "Project not found.";
                    return RedirectToAction(nameof(ProjectList));
                }
                ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
                return View(project);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading Project for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading project.";
                return RedirectToAction(nameof(ProjectList));
            }
        }

        [HttpPost]
        //[ValidateAntiForgeryToken]
        public async Task<ActionResult> ProjectEdit(Project project)
        {
            try
            {
                ModelState.Remove("Organization.Name");
                if (!ModelState.IsValid)
                {
                    ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
                    return View(project);
                }

                await _accountService.UpdateProjectAsync(project);
                TempData["SuccessMessage"] = "Project updated successfully.";
                return RedirectToAction(nameof(ProjectList));
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Project: {project.ProjectID}", ex);
                TempData["ErrorMessage"] = "An error occurred while updating project.";
                ViewBag.Organizations = await _accountService.GetAllOrganizationsAsync();
                return View(project);
            }
        }

        [HttpDelete]
        public async Task<JsonResult> ProjectDelete(int id)
        {
            try
            {
                var (success, message) = await _accountService.DeleteProjectAsync(id);
                return Json(new { success, message });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Project: {id}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        #endregion
    }
}

