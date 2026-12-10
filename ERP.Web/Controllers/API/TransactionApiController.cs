// ERP.Web/Controllers/Api/TransactionApiController.cs
using ERP.Web.Filters;
using ERP.Common.Security;
using System;
using System.Collections.Generic;
using System.Linq;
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

namespace ERP.Web.Controllers.Api
{
    [Http.RoutePrefix("api/transaction")]
    [JwtAuthenticationWrite(ErpRoles.AccountingView, ErpRoles.TransactionEntry)]
    public class TransactionApiController : BaseApiController
    {
        private readonly ITransactionsService _transactionService;
        private readonly IAccountService _accountService;

        public TransactionApiController()
        {
            _transactionService = Mvc.DependencyResolver.Current.GetService<ITransactionsService>();
            _accountService = Mvc.DependencyResolver.Current.GetService<IAccountService>();
        }

        public TransactionApiController(ITransactionsService transactionService, IAccountService accountService, ILog logger)
        {
            _transactionService = transactionService;
            _accountService = accountService;
            _logger = logger;
        }

        #region Transaction CRUD APIs

        [Http.HttpGet]
        [Http.Route("")]
        public async Task<IHttpActionResult> GetTransactions(
            [Http.FromUri] int pageNumber = 1,
            [Http.FromUri] int pageSize = 10,
            [Http.FromUri] string accountName = null,
            [Http.FromUri] string projectName = null,
            [Http.FromUri] string organizationName = null,
            [Http.FromUri] string referenceNumber = null,
            [Http.FromUri] decimal? minDebit = null,
            [Http.FromUri] decimal? minCredit = null,
            [Http.FromUri] string searchText = null,
            [Http.FromUri] bool? isDebit = null,
            [Http.FromUri] bool? isCredit = null,
            [Http.FromUri] DateTime? startDate = null,
            [Http.FromUri] DateTime? endDate = null,
            [Http.FromUri] int? accountTypeId = null,
            [Http.FromUri] int? headId = null)
        {
            try
            {
                var (transactions, totalCount) = await _transactionService.GetFilteredListAsync(
                    accountName, projectName, organizationName, referenceNumber,
                    minDebit, minCredit, searchText, isDebit, isCredit,
                    startDate, endDate, accountTypeId, headId, pageNumber, pageSize);

                return SuccessResponseWithPagination(transactions, totalCount, pageNumber, pageSize, "Transactions retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error fetching transactions", ex);
                return ErrorResponse(ex, "Failed to retrieve transactions");
            }
        }

        [Http.HttpGet]
        [Http.Route("{id:long}")]
        public async Task<IHttpActionResult> GetTransactionById(long id)
        {
            try
            {
                var transaction = await _transactionService.GetByIdAsync(id);
                if (transaction == null)
                    return NotFoundResponse("Transaction not found");

                return SuccessResponse(transaction, "Transaction retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error fetching transaction {id}", ex);
                return ErrorResponse(ex, "Failed to retrieve transaction");
            }
        }

        [Http.HttpPost]
        [Http.Route("")]
        public async Task<IHttpActionResult> CreateTransaction([Http.FromBody] Transaction model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                model.CreatedBy = GetCurrentUserId();
                model.CreatedDate = DateTime.Now;

                var id = await _transactionService.CreateAsync(model);
                var created = await _transactionService.GetByIdAsync(id);

                return SuccessResponse(created, "Transaction created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating transaction", ex);
                return ErrorResponse(ex, "Failed to create transaction");
            }
        }

        [Http.HttpPut]
        [Http.Route("{id:long}")]
        public async Task<IHttpActionResult> UpdateTransaction(long id, [Http.FromBody] Transaction model)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequestResponse("Invalid model data");

                if (id != model.TransactionID)
                    return BadRequestResponse("ID mismatch");

                model.UpdatedBy = GetCurrentUserId();
                model.UpdatedDate = DateTime.Now;

                var success = await _transactionService.UpdateAsync(model);
                if (!success)
                    return NotFoundResponse("Transaction not found");

                var updated = await _transactionService.GetByIdAsync(id);
                return SuccessResponse(updated, "Transaction updated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating transaction {id}", ex);
                return ErrorResponse(ex, "Failed to update transaction");
            }
        }

        [Http.HttpDelete]
        [Http.Route("{id:long}")]
        public async Task<IHttpActionResult> DeleteTransaction(long id)
        {
            try
            {
                var currentUserId = GetCurrentUserId();
                var result = await _transactionService.DeleteTransactionAsync(id, currentUserId);

                if (result.Success)
                    return SuccessResponse(new { Deleted = true, Message = result.Message }, "Transaction deleted successfully");
                else
                    return BadRequestResponse(result.Message);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting transaction {id}", ex);
                return ErrorResponse(ex, "Failed to delete transaction");
            }
        }

        #endregion

        #region Bulk Operations

        [Http.HttpPost]
        [Http.Route("bulk")]
        public async Task<IHttpActionResult> BulkCreate([Http.FromBody] List<Transaction> transactions)
        {
            try
            {
                if (transactions == null || !transactions.Any())
                    return BadRequestResponse("No transactions provided");

                var batchReference = await _transactionService.CreateBulkTransactionAsync(transactions);
                return SuccessResponse(new { BatchReference = batchReference }, "Bulk transactions created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error creating bulk transactions", ex);
                return ErrorResponse(ex, "Failed to create bulk transactions");
            }
        }

        [Http.HttpPost]
        [Http.Route("bulk-import")]
        public async Task<IHttpActionResult> BulkImport([Http.FromBody] List<BulkImportRow> rows)
        {
            try
            {
                if (rows == null || !rows.Any())
                    return BadRequestResponse("No rows provided");

                var result = await _transactionService.ProcessBulkImportAsync(rows);
                return SuccessResponse(new { Success = result }, result ? "Import successful" : "Import failed");
            }
            catch (Exception ex)
            {
                _logger.Error("Error during bulk import", ex);
                return ErrorResponse(ex, "Failed to process bulk import");
            }
        }

        #endregion

        #region Approval APIs

        [Http.HttpGet]
        [Http.Route("pending-approvals")]
        public async Task<IHttpActionResult> GetPendingApprovals(
            [Http.FromUri] int pageNumber = 1,
            [Http.FromUri] int pageSize = 10)
        {
            try
            {
                var (items, totalCount) = await _transactionService.GetPendingApprovalsAsync(pageNumber, pageSize);
                return SuccessResponseWithPagination(items, totalCount, pageNumber, pageSize, "Pending approvals retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting pending approvals", ex);
                return ErrorResponse(ex, "Failed to retrieve pending approvals");
            }
        }

        [Http.HttpPost]
        [Http.Route("{id:long}/submit")]
        public async Task<IHttpActionResult> SubmitForApproval(long id)
        {
            try
            {
                var result = await _transactionService.SubmitForApprovalAsync(id, GetCurrentUserId());
                return SuccessResponse(new { Success = result }, result ? "Submitted for approval" : "Failed to submit");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error submitting {id} for approval", ex);
                return ErrorResponse(ex, "Failed to submit for approval");
            }
        }

        [Http.HttpPost]
        [Http.Route("{id:long}/approve")]
        [JwtAuthentication(ErpRoles.JournalApprove)]
        public async Task<IHttpActionResult> ApproveTransaction(long id, [Http.FromBody] ApprovalRequest request)
        {
            try
            {
                var result = await _transactionService.ApproveTransactionAsync(id, GetCurrentUserId(), request?.Comments);
                return SuccessResponse(new { Success = result }, result ? "Transaction approved" : "Failed to approve");
            }
            catch (InvalidOperationException ex)
            {
                // business rule (not pending, not found, maker-checker): a 400 with the reason, not a server error
                return BadRequestResponse(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error approving {id}", ex);
                return ErrorResponse(ex, "Failed to approve transaction");
            }
        }

        [Http.HttpPost]
        [Http.Route("{id:long}/reject")]
        [JwtAuthentication(ErpRoles.JournalApprove)]
        public async Task<IHttpActionResult> RejectTransaction(long id, [Http.FromBody] RejectRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.RejectionReason))
                    return BadRequestResponse("Rejection reason is required");

                var result = await _transactionService.RejectTransactionAsync(id, GetCurrentUserId(), request.RejectionReason);
                return SuccessResponse(new { Success = result }, result ? "Transaction rejected" : "Failed to reject");
            }
            catch (InvalidOperationException ex)
            {
                return BadRequestResponse(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error rejecting {id}", ex);
                return ErrorResponse(ex, "Failed to reject transaction");
            }
        }

        #endregion

        #region Adjustment APIs

        [Http.HttpGet]
        [Http.Route("{id:long}/for-adjustment")]
        public async Task<IHttpActionResult> GetTransactionForAdjustment(long id)
        {
            try
            {
                var transaction = await _transactionService.GetByIdAsync(id);
                if (transaction == null)
                    return NotFoundResponse("Transaction not found");

                return SuccessResponse(transaction, "Transaction retrieved for adjustment");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error getting transaction {id} for adjustment", ex);
                return ErrorResponse(ex, "Failed to retrieve transaction");
            }
        }

        [Http.HttpPost]
        [Http.Route("{id:long}/reversal")]
        [JwtAuthentication(ErpRoles.AccountingManage)]
        public async Task<IHttpActionResult> CreateReversal(long id, [Http.FromBody] ReversalRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.Reason))
                    return BadRequestResponse("Reason is required");

                var result = await _transactionService.CreateReversalAsync(id, request.Reason, GetCurrentUserId());
                return SuccessResponse(result, "Reversal created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error creating reversal for {id}", ex);
                return ErrorResponse(ex, "Failed to create reversal");
            }
        }

        [Http.HttpPost]
        [Http.Route("{id:long}/correction")]
        [JwtAuthentication(ErpRoles.AccountingManage)]
        public async Task<IHttpActionResult> CreateCorrection(long id, [Http.FromBody] CorrectionRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.Reason))
                    return BadRequestResponse("Reason is required");

                if (request.Corrections == null || !request.Corrections.Any())
                    return BadRequestResponse("Correction details are required");

                var result = await _transactionService.CreateCorrectionAsync(id, request.Reason, request.Corrections, GetCurrentUserId());
                return SuccessResponse(result, "Correction created successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error creating correction for {id}", ex);
                return ErrorResponse(ex, "Failed to create correction");
            }
        }

        [Http.HttpGet]
        [Http.Route("adjustments")]
        public async Task<IHttpActionResult> GetAdjustments(
            [Http.FromUri] int pageNumber = 1,
            [Http.FromUri] int pageSize = 10)
        {
            try
            {
                var items = await _transactionService.GetAdjustmentsAsync(pageNumber, pageSize);
                var totalCount = await _transactionService.GetAdjustmentsCountAsync();

                return SuccessResponseWithPagination(items, totalCount, pageNumber, pageSize, "Adjustments retrieved successfully");
            }
            catch (Exception ex)
            {
                _logger.Error("Error getting adjustments", ex);
                return ErrorResponse(ex, "Failed to retrieve adjustments");
            }
        }

        [Http.HttpPost]
        [Http.Route("adjustments/{adjustmentId:long}/process")]
        [JwtAuthentication(ErpRoles.AccountingManage)]
        public async Task<IHttpActionResult> ProcessAdjustment(long adjustmentId)
        {
            try
            {
                var result = await _transactionService.ProcessAdjustmentAsync(adjustmentId);
                return SuccessResponse(new { Success = result }, result ? "Adjustment processed successfully" : "Failed to process");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error processing adjustment {adjustmentId}", ex);
                return ErrorResponse(ex, "Failed to process adjustment");
            }
        }

        [Http.HttpDelete]
        [Http.Route("adjustments/{adjustmentId:long}")]
        [JwtAuthentication(ErpRoles.AccountingManage)]
        public async Task<IHttpActionResult> DeleteAdjustment(long adjustmentId)
        {
            try
            {
                var result = await _transactionService.DeleteAdjustmentAsync(adjustmentId);
                return SuccessResponse(new { Success = result.Success, Message = result.Message }, "Adjustment deleted successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting adjustment {adjustmentId}", ex);
                return ErrorResponse(ex, "Failed to delete adjustment");
            }
        }

        #endregion

        #region Utility APIs

        [Http.HttpGet]
        [Http.Route("generate-reference")]
        public async Task<IHttpActionResult> GenerateReference(int projectId, int orgId)
        {
            try
            {
                if (projectId <= 0 || orgId <= 0)
                    return BadRequestResponse("ProjectID and OrgID must be greater than 0");

                var project = await _accountService.GetProjectByIdAsync(projectId);
                var org = await _accountService.GetOrganizationByIdAsync(orgId);

                if (project == null || org == null)
                    return NotFoundResponse("Project or Organization not found");

                string projectName = project.Name ?? "";
                string orgName = org.Name ?? "";

                string orgPart = orgName.Length <= 3 ? orgName : orgName.Substring(0, 3);
                string projPart = projectName.Length <= 4 ? projectName : projectName.Substring(0, 4);
                string key = $"{orgPart.ToUpper()}{projPart.ToUpper()}";

                int count = await _transactionService.GetTransactionCountAsync(projectId, orgId);
                int nextSeq = count + 1;
                string referenceNumber = $"{key}{nextSeq:D6}";

                return SuccessResponse(new { ReferenceNumber = referenceNumber }, "Reference number generated successfully");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error generating reference for Project: {projectId}, Org: {orgId}", ex);
                return ErrorResponse(ex, "Failed to generate reference number");
            }
        }

        #endregion
    }

    #region Request/Response Models

    public class ApprovalRequest
    {
        public string Comments { get; set; }
    }

    public class RejectRequest
    {
        public string RejectionReason { get; set; }
    }

    public class ReversalRequest
    {
        public string Reason { get; set; }
    }

    public class CorrectionRequest
    {
        public string Reason { get; set; }
        public List<AdjustmentDetail> Corrections { get; set; }
    }

    #endregion
}