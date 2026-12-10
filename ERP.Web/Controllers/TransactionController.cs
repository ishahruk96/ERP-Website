using ERP.Web.Filters;
using ERP.Common.Security;
using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Implementations;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>Journals. Phase 3: view = AccountingView, data entry = TransactionEntry, approve = JournalApprove,
    /// reversal / correction / adjustments = AccountingManage.</summary>
    [CustomAuthorize(ErpRoles.AccountingView)]
    [WriteAuthorize(ErpRoles.TransactionEntry)]
    public class TransactionController : BaseController
    {
        private readonly ITransactionsService _repo;
        private readonly IAccountService _accountService;
        private readonly ILog _logger;

        public TransactionController(ITransactionsService repo, IAccountService accountService, ILog logger)
        {
            _repo = repo;
            _logger = logger;
            _accountService = accountService;
        }

        // Parameterless constructor for dependency injection
        //public TransactionController() : this(
        //    DependencyResolver.Current.GetService<ITransactionsService>(),
        //    DependencyResolver.Current.GetService<IAccountService>(),
        //    LogManager.GetLogger(typeof(TransactionController))
        //)
        //{
        //}

        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> Filter(
            string accountName,
            string projectName,
            string organizationName,
            string referenceNumber,
            decimal? minDebit,
            decimal? minCredit,
            string searchText,
            bool? isDebit,
            bool? isCredit,
            int pageNumber = 1,
            int pageSize = 10)
        {
            try
            {
                var (transactions, totalCount) = await _repo.GetFilteredAsync(
                    accountName, projectName, organizationName, referenceNumber,
                    minDebit, minCredit, searchText, isDebit, isCredit, pageNumber, pageSize);

                return Json(new
                {
                    data = transactions,
                    totalCount,
                    currentPage = pageNumber,
                    pageSize,
                    totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                    success = true
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching transactions in Filter", ex);
                return Json(new { message = "Error fetching transactions", error = ERP.Web.Filters.SafeError.Message(ex), success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> FilterList(
            string accountName,
            string projectName,
            string organizationName,
            string referenceNumber,
            decimal? minDebit,
            decimal? minCredit,
            string searchText,
            bool? isDebit,
            bool? isCredit,
            DateTime? startDate,
            DateTime? endDate,
            int? accountTypeId,
            int? headId,
            int pageNumber = 1,
            int pageSize = 10)
        {
            try
            {
                var (transactions, totalCount) = await _repo.GetFilteredListAsync(
                    accountName, projectName, organizationName, referenceNumber,
                    minDebit, minCredit, searchText, isDebit, isCredit, startDate, endDate, accountTypeId, headId, pageNumber, pageSize);

                return Json(new
                {
                    data = transactions,
                    totalCount,
                    currentPage = pageNumber,
                    pageSize,
                    totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                    success = true
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching transactions in FilterList", ex);
                return Json(new { message = "Error fetching transactions", error = ERP.Web.Filters.SafeError.Message(ex), success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAll()
        {
            try
            {
                var list = await _repo.GetAllAsync();
                return Json(new { data = list, success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting all transactions", ex);
                return Json(new { message = "Failed to retrieve transactions", error = ERP.Web.Filters.SafeError.Message(ex), success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetById(long id)
        {
            try
            {
                var item = await _repo.GetByIdAsync(id);
                if (item == null)
                    return Json(new { message = "Transaction not found", success = false }, JsonRequestBehavior.AllowGet);

                return Json(new { data = item, success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error retrieving transaction with ID: {id}", ex);
                return Json(new { message = "Error retrieving transaction", error = ERP.Web.Filters.SafeError.Message(ex), success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public ActionResult Create()
        {
            var model = new Transaction
            {
                TransactionDate = DateTime.Now,
                Details = new List<TransactionDetail> { new TransactionDetail() }
            };
            return View(model);
        }

        [HttpGet]
        public async Task<ActionResult> Details(long id)
        {
            try
            {
                var tran = await _repo.GetByIdAsync(id);
                if (tran == null)
                {
                    TempData["ErrorMessage"] = "Transaction not found.";
                    return RedirectToAction("Index");
                }
                // There is no Details view; the Edit page shows the full journal (and blocks saving
                // when the transaction is no longer editable).
                return RedirectToAction("Edit", new { id });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading transaction details for ID: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading transaction details.";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        public async Task<JsonResult> CreateAPI(Transaction model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = new List<string>();
                    foreach (var state in ModelState.Values)
                    {
                        foreach (var error in state.Errors)
                        {
                            errors.Add(error.ErrorMessage);
                        }
                    }
                    return Json(new { message = "Invalid model state", errors = errors, success = false });
                }

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;
                long id = await _repo.CreateAsync(model);
                return Json(new { message = "Transaction created successfully", id, success = true });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating transaction", ex);


                return Json(new
                {
                    message = "Failed to create transaction",
                    error = ERP.Web.Filters.SafeError.Message(ex),
                    success = false
                });
            }
        }

        [HttpGet]
        public async Task<ActionResult> Edit(int id)
        {
            try
            {
                var transaction = await _repo.GetByIdAsync(id);
                if (transaction == null)
                {
                    TempData["ErrorMessage"] = "Transaction not found.";
                    return RedirectToAction("Index");
                }
                return View(transaction);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error loading transaction for edit: {id}", ex);
                TempData["ErrorMessage"] = "An error occurred while loading transaction.";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        public async Task<JsonResult> UpdateAPI(Transaction model)
        {
            try
            {
                if (model.TransactionID == 0)
                    return Json(new { message = "TransactionID is required", success = false });

                if (!ModelState.IsValid)
                {
                    var errors = new List<string>();
                    foreach (var state in ModelState.Values)
                    {
                        foreach (var error in state.Errors)
                        {
                            errors.Add(error.ErrorMessage);
                        }
                    }
                    return Json(new { message = "Invalid model state", errors = errors, success = false });
                }

                model.UpdatedBy = GetCurrentUserId();
                model.UpdatedDate = DateTime.Now;
                var success = await _repo.UpdateAsync(model);
                if (success)
                    return Json(new { message = "Transaction updated successfully", success = true });
                else
                    return Json(new { message = "Transaction not found", success = false });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating transaction: {model.TransactionID}", ex);


                return Json(new
                {
                    message = "Failed to update transaction",
                    error = ERP.Web.Filters.SafeError.Message(ex),
                    success = false
                });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteDetail(long id)
        {
            try
            {
                long lgId = id;
                var success = await _repo.DeleteDetailAsync(lgId);
                if (success)
                    return Json(new { message = "Detail deleted successfully", success = true });
                else
                    return Json(new { message = "Detail not found", success = false });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting detail: {id}", ex);
                return Json(new { message = "Error deleting detail", error = ERP.Web.Filters.SafeError.Message(ex), success = false });
            }
        }

        [HttpPost]
        public async Task<JsonResult> DeleteDetailByGroupId(int groupId, int trnsId)
        {
            try
            {
                var success = await _repo.DeleteDetailByGroupIdandTrnsId(groupId, trnsId);
                if (success)
                    return Json(new { message = "Detail deleted successfully", success = true });
                else
                    return Json(new { message = "Detail not found", success = false });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting detail", ex);
                return Json(new { message = "Error deleting detail", error = ERP.Web.Filters.SafeError.Message(ex), success = false });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetTotalDebitByAccId(int id)
        {
            try
            {
                var totalAmt = await _repo.GetTotalDebitByAccountIdAsync(id);
                return Json(new { data = totalAmt, success = true }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting total debit for account ID: {id}", ex);
                return Json(new { message = "Error retrieving operation", error = ERP.Web.Filters.SafeError.Message(ex), success = false }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GenerateReference(int projectId, int orgId)
        {
            try
            {
                if (projectId <= 0 || orgId <= 0)
                    return Json(new { success = false, message = "ProjectID and OrgID must be greater than 0." }, JsonRequestBehavior.AllowGet);

                // Get Project and Org from service
                var project = await _accountService.GetProjectByIdAsync(projectId);
                var org = await _accountService.GetOrganizationByIdAsync(orgId);

                if (project == null || org == null)
                    return Json(new { success = false, message = "Project or Organization not found." }, JsonRequestBehavior.AllowGet);

                string projectName = project.Name ?? "";
                string orgName = org.Name ?? "";

                // Truncate names according to rules
                string orgPart = orgName.Length <= 3 ? orgName : orgName.Substring(0, 3);
                string projPart = projectName.Length <= 4 ? projectName : projectName.Substring(0, 4);

                string key = $"{orgPart.ToUpper()}{projPart.ToUpper()}";

                // Get the current count of existing transactions for this project+org
                int count = await _repo.GetTransactionCountAsync(projectId, orgId);

                // Increment for next sequence
                int nextSeq = count + 1;

                // Format reference number
                string referenceNumber = $"{key}{nextSeq:D6}";

                return Json(new
                {
                    success = true,
                    referenceNumber,
                    message = "Reference number generated successfully."
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating reference for Project: {projectId}, Org: {orgId}", ex);
                return Json(new { success = false, message = "Error generating reference number." }, JsonRequestBehavior.AllowGet);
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
                _logger.Error("Error getting account tree", ex);
                return Json(new { Success = false, Message = "Error loading account tree." }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> Delete(int id)
        {
            try
            {
                long longId = id;
                Guid currentUserId = GetCurrentUserId(); // Replace with your logged-in user's Guid

                var result = await _repo.DeleteTransactionAsync(longId, currentUserId);

                if (result.Success)
                    return Json(new { Success = true, Message = result.Message });
                else
                    return Json(new { Success = false, Message = result.Message });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting transaction with ID: {id}", ex);
                return Json(new { Success = false, Message = "An error occurred while deleting the transaction." });
            }
        }


        #region new code
        // ERP.Web/Controllers/TransactionController.cs
        // Add these actions to the existing controller

        [HttpGet]
        public ActionResult BulkCreate()
        {
            return View();
        }

        [HttpPost]
        public async Task<JsonResult> BulkCreate(List<Transaction> transactions)
        {
            try
            {
                if (transactions == null || !transactions.Any())
                    return Json(new { success = false, message = "No transactions provided" });

                var userId = GetCurrentUserId();
                foreach (var t in transactions)
                {
                    t.CreatedBy = userId;
                    foreach (var d in t.Details ?? new List<TransactionDetail>())
                        d.CreatedBy = userId;
                }

                var batchReference = await _repo.CreateBulkTransactionAsync(transactions);
                return Json(new { success = true, batchReference, message = "Bulk transactions created successfully" });
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating bulk transactions", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        public async Task<JsonResult> BulkImport(List<BulkImportRow> rows)
        {
            try
            {
                if (rows == null || !rows.Any())
                    return Json(new { success = false, message = "No rows provided" });

                var userId = GetCurrentUserId();
                foreach (var r in rows)
                    r.CreatedBy = userId;

                var result = await _repo.ProcessBulkImportAsync(rows);
                return Json(new { success = result, message = result ? "Import successful" : "Import failed" });
            }
            catch (Exception ex)
            {
                _logger.Error("Error during bulk import", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetPendingApprovals(int pageNumber = 1, int pageSize = 10)
        {
            try
            {
                var (items, totalCount) = await _repo.GetPendingApprovalsAsync(pageNumber, pageSize);
                return Json(new
                {
                    success = true,
                    data = items,
                    totalCount,
                    currentPage = pageNumber,
                    pageSize,
                    totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting pending approvals", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public async Task<JsonResult> SubmitForApproval(long transactionId)
        {
            try
            {
                var result = await _repo.SubmitForApprovalAsync(transactionId, GetCurrentUserId());
                return Json(new { success = result, message = result ? "Submitted for approval" : "Failed to submit" });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error submitting {transactionId} for approval", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.JournalApprove)]
        public async Task<JsonResult> ApproveTransaction(long transactionId, string comments = null)
        {
            try
            {
                var result = await _repo.ApproveTransactionAsync(transactionId, GetCurrentUserId(), comments);
                return Json(new { success = result, message = result ? "Transaction approved" : "Failed to approve" });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error approving {transactionId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.JournalApprove)]
        public async Task<JsonResult> RejectTransaction(long transactionId, string rejectionReason)
        {
            try
            {
                if (string.IsNullOrEmpty(rejectionReason))
                    return Json(new { success = false, message = "Rejection reason is required" });

                var result = await _repo.RejectTransactionAsync(transactionId, GetCurrentUserId(), rejectionReason);
                return Json(new { success = result, message = result ? "Transaction rejected" : "Failed to reject" });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error rejecting {transactionId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<ActionResult> CreateReversal(long transactionId)
        {
            var transaction = await _repo.GetByIdAsync(transactionId);
            if (transaction == null)
            {
                TempData["ErrorMessage"] = "Transaction not found";
                return RedirectToAction("Index");
            }
            ViewBag.Transaction = transaction;
            return View();
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<JsonResult> CreateReversal(long transactionId, string reason)
        {
            try
            {
                if (string.IsNullOrEmpty(reason))
                    return Json(new { success = false, message = "Reason is required" });

                var result = await _repo.CreateReversalAsync(transactionId, reason, GetCurrentUserId());
                return Json(new { success = true, data = result, message = "Reversal created successfully" });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error creating reversal for {transactionId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<ActionResult> CreateCorrection(long transactionId)
        {
            var transaction = await _repo.GetByIdAsync(transactionId);
            if (transaction == null)
            {
                TempData["ErrorMessage"] = "Transaction not found";
                return RedirectToAction("Index");
            }
            ViewBag.Transaction = transaction;
            ViewBag.Accounts = await _accountService.GetAllAccountAsync();
            return View();
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<JsonResult> CreateCorrection(long transactionId, string reason, List<AdjustmentDetail> corrections)
        {
            try
            {
                if (string.IsNullOrEmpty(reason))
                    return Json(new { success = false, message = "Reason is required" });

                if (corrections == null || !corrections.Any())
                    return Json(new { success = false, message = "Correction details are required" });

                var result = await _repo.CreateCorrectionAsync(transactionId, reason, corrections, GetCurrentUserId());
                return Json(new { success = true, data = result, message = "Correction created successfully" });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error creating correction for {transactionId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetTransactionForAdjustment(long transactionId)
        {
            try
            {
                var transaction = await _repo.GetByIdAsync(transactionId);
                if (transaction == null)
                    return Json(new { success = false, message = "Transaction not found" }, JsonRequestBehavior.AllowGet);

                return Json(new { success = true, data = transaction }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting transaction {transactionId} for adjustment", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion


        #region extra part
        // ============ APPROVAL METHODS ============
        [HttpGet]
        public ActionResult Approvals()
        {
            return View();
        }

        //[HttpGet]
        //public async Task<JsonResult> GetPendingApprovals(int pageNumber = 1, int pageSize = 10)
        //{
        //    try
        //    {
        //        var (items, totalCount) = await _repo.GetPendingApprovalsAsync(pageNumber, pageSize);
        //        return Json(new
        //        {
        //            success = true,
        //            data = items,
        //            totalCount,
        //            currentPage = pageNumber,
        //            pageSize,
        //            totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        //        }, JsonRequestBehavior.AllowGet);
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error("Error getting pending approvals", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
        //    }
        //}

        //[HttpPost]
        //public async Task<JsonResult> SubmitForApproval(long transactionId)
        //{
        //    try
        //    {
        //        var userId = GetCurrentUserId();
        //        var result = await _repo.SubmitForApprovalAsync(transactionId, userId);
        //        return Json(new
        //        {
        //            success = result,
        //            message = result ? "Submitted for approval" : "Failed to submit"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error submitting {transactionId} for approval", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        //[HttpPost]
        //public async Task<JsonResult> ApproveTransaction(long transactionId, string comments = null)
        //{
        //    try
        //    {
        //        var userId = GetCurrentUserId();
        //        var result = await _repo.ApproveTransactionAsync(transactionId, userId, comments);
        //        return Json(new
        //        {
        //            success = result,
        //            message = result ? "Transaction approved" : "Failed to approve"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error approving {transactionId}", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        //[HttpPost]
        //public async Task<JsonResult> RejectTransaction(long transactionId, string rejectionReason)
        //{
        //    try
        //    {
        //        if (string.IsNullOrEmpty(rejectionReason))
        //            return Json(new { success = false, message = "Rejection reason is required" });

        //        var userId = GetCurrentUserId();
        //        var result = await _repo.RejectTransactionAsync(transactionId, rejectionReason, userId);
        //        return Json(new
        //        {
        //            success = result,
        //            message = result ? "Transaction rejected" : "Failed to reject"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error rejecting {transactionId}", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        // ============ ADJUSTMENT/REVERSAL METHODS ============

        [HttpGet]
        public ActionResult Adjustments()
        {
            return View();
        }

        [HttpGet]
        public async Task<JsonResult> GetAdjustments(int pageNumber = 1, int pageSize = 10)
        {
            try
            {
                var items = await _repo.GetAdjustmentsAsync(pageNumber, pageSize);
                var totalCount = await _repo.GetAdjustmentsCountAsync();

                return Json(new
                {
                    success = true,
                    data = items,
                    totalCount,
                    currentPage = pageNumber,
                    pageSize,
                    totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting adjustments", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAdjustmentById(long adjustmentId)
        {
            try
            {
                // Adjustment volume is small; reuse the paged list instead of a second query path
                var count = await _repo.GetAdjustmentsCountAsync();
                var items = await _repo.GetAdjustmentsAsync(1, Math.Max(count, 1));
                var item = items.FirstOrDefault(a => a.AdjustmentID == adjustmentId);
                if (item == null)
                    return Json(new { success = false, message = "Adjustment not found" }, JsonRequestBehavior.AllowGet);
                return Json(new { success = true, data = item }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting adjustment {adjustmentId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        //[HttpGet]
        //public async Task<ActionResult> CreateReversal(long transactionId)
        //{
        //    var transaction = await _repo.GetByIdAsync(transactionId);
        //    if (transaction == null)
        //    {
        //        TempData["ErrorMessage"] = "Transaction not found";
        //        return RedirectToAction("Index");
        //    }
        //    ViewBag.Transaction = transaction;
        //    return View();
        //}

        //[HttpPost]
        //public async Task<JsonResult> CreateReversal(long transactionId, string reason)
        //{
        //    try
        //    {
        //        if (string.IsNullOrEmpty(reason))
        //            return Json(new { success = false, message = "Reason is required" });

        //        var result = await _repo.CreateReversalAsync(transactionId, reason, GetCurrentUserId());
        //        return Json(new
        //        {
        //            success = true,
        //            data = result,
        //            message = "Reversal created successfully"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error creating reversal for {transactionId}", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        //[HttpGet]
        //public async Task<ActionResult> CreateCorrection(long transactionId)
        //{
        //    var transaction = await _repo.GetByIdAsync(transactionId);
        //    if (transaction == null)
        //    {
        //        TempData["ErrorMessage"] = "Transaction not found";
        //        return RedirectToAction("Index");
        //    }
        //    ViewBag.Transaction = transaction;
        //    ViewBag.Accounts = await _accountService.GetAllAccountAsync();
        //    return View();
        //}

        //[HttpPost]
        //public async Task<JsonResult> CreateCorrection(long transactionId, string reason, List<AdjustmentDetail> details)
        //{
        //    try
        //    {
        //        if (string.IsNullOrEmpty(reason))
        //            return Json(new { success = false, message = "Reason is required" });

        //        if (details == null || details.Count == 0)
        //            return Json(new { success = false, message = "Correction details are required" });

        //        var result = await _repo.CreateCorrectionAsync(transactionId, reason, details);
        //        return Json(new
        //        {
        //            success = true,
        //            data = result,
        //            message = "Correction created successfully"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.Error($"Error creating correction for {transactionId}", ex);
        //        return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
        //    }
        //}

        [HttpPost]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<JsonResult> ProcessAdjustment(long adjustmentId)
        {
            try
            {
                var result = await _repo.ProcessAdjustmentAsync(adjustmentId);
                return Json(new
                {
                    success = result,
                    message = result ? "Adjustment processed successfully" : "Failed to process"
                });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error processing adjustment {adjustmentId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }

        [HttpGet]
        public async Task<JsonResult> GetAdjustmentDetails(long adjustmentId)
        {
            try
            {
                var details = await _repo.GetAdjustmentDetailsAsync(adjustmentId);
                return Json(new { success = true, data = details }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting adjustment details {adjustmentId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.AccountingManage)]
        public async Task<JsonResult> DeleteAdjustment(long adjustmentId)
        {
            try
            {
                var result = await _repo.DeleteAdjustmentAsync(adjustmentId);
                return Json(new { success = result.Success, message = result.Message });
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting adjustment {adjustmentId}", ex);
                return Json(new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) });
            }
        }
        #endregion
    }


}