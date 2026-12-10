using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class TransactionsService : ITransactionsService
    {
        private readonly ITransactionsRepository _transactionsRepository;
        private readonly IAuditService _audit;

        public TransactionsService(ITransactionsRepository transactionsRepository, IAuditService audit)
        {
            _transactionsRepository = transactionsRepository;
            _audit = audit;
        }

        // Journals posted by payroll / salary payments / loans. They are changed only through the payroll
        // screens (payment cancellation), otherwise the payroll status and the ledger would disagree.
        private static readonly string[] SystemJournalPrefixes = { "PAY-", "SALPAY-", "LOAN-" };

        private static void EnsureNotSystemJournal(Transaction t)
        {
            var reference = t?.ReferenceNumber ?? "";
            if (SystemJournalPrefixes.Any(p => reference.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(
                    $"Journal {reference} was posted by Payroll. Cancel the salary payment (Payroll > Payments) or contact the payroll approver instead of changing it here.");
        }

        private static object JournalAuditView(Transaction t)
        {
            if (t == null) return null;
            return new
            {
                t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description, t.Status, t.OrganizationID, t.ProjectID,
                Lines = (t.Details ?? new List<TransactionDetail>()).Select(d => new { d.DetailID, d.AccountID, d.Debit, d.Credit })
            };
        }

        #region Validation

        /// <summary>
        /// Double-entry rules every journal must satisfy before it is saved:
        ///  - at least two lines, each line has an account
        ///  - amounts are not negative and a line is either a debit or a credit
        ///  - total debit = total credit and the journal is not zero
        /// </summary>
        public static void ValidateJournal(Transaction model)
        {
            if (model == null)
                throw new ArgumentException("Transaction is required.");

            if (model.OrganizationID <= 0 || model.ProjectID <= 0)
                throw new InvalidOperationException("Organization and project are required.");

            var lines = (model.Details ?? new List<TransactionDetail>()).Where(d => !d.IsDeleted).ToList();
            if (lines.Count < 2)
                throw new InvalidOperationException("A journal needs at least two lines (one debit and one credit).");

            for (int i = 0; i < lines.Count; i++)
            {
                var d = lines[i];
                if (d.AccountID <= 0)
                    throw new InvalidOperationException($"Line {i + 1}: account is required.");
                if (d.Debit < 0 || d.Credit < 0)
                    throw new InvalidOperationException($"Line {i + 1}: amounts can not be negative.");
                if (d.Debit > 0 && d.Credit > 0)
                    throw new InvalidOperationException($"Line {i + 1}: a line can be either debit or credit, not both.");
                if (d.Debit == 0 && d.Credit == 0)
                    throw new InvalidOperationException($"Line {i + 1}: enter a debit or a credit amount.");
            }

            var totalDebit = Math.Round(lines.Sum(d => d.Debit), 2);
            var totalCredit = Math.Round(lines.Sum(d => d.Credit), 2);
            if (totalDebit != totalCredit)
                throw new InvalidOperationException($"Journal is not balanced: total debit {totalDebit:N2} <> total credit {totalCredit:N2}.");
        }

        #endregion

        public async Task<List<Transaction>> GetAllAsync()
        {
            return await _transactionsRepository.GetAllAsync();
        }

        public async Task<Transaction> GetByIdAsync(long id)
        {
            return await _transactionsRepository.GetByIdAsync(id);
        }

        public async Task<long> CreateAsync(Transaction model)
        {
            ValidateJournal(model);
            // New manual journals always start as Draft; system postings use the posting service.
            if (string.IsNullOrEmpty(model.Status) || model.Status == TransactionStatusRules.PendingApproval || model.Status == TransactionStatusRules.Approved)
                model.Status = TransactionStatusRules.Draft;
            var id = await _transactionsRepository.CreateAsync(model);
            await _audit.LogAsync(AuditModules.Accounting, "JournalCreated", "Transaction", id,
                $"Journal {model.ReferenceNumber} created ({(model.Details ?? new List<TransactionDetail>()).Sum(d => d.Debit):N2})", null, JournalAuditView(model));
            return id;
        }

        public async Task<bool> UpdateAsync(Transaction model)
        {
            var existing = await _transactionsRepository.GetByIdAsync(model.TransactionID);
            if (existing == null)
                return false;

            if (!TransactionStatusRules.IsEditable(existing.Status))
                throw new InvalidOperationException($"A transaction in '{existing.Status}' status can not be edited. Create a reversal or correction instead.");

            // Validate the journal as it will look after the update (existing lines merged with the posted lines)
            var merged = new Transaction
            {
                OrganizationID = existing.OrganizationID,
                ProjectID = existing.ProjectID,
                Details = existing.Details
                    .Where(e => model.Details == null || !model.Details.Any(m => m.DetailID == e.DetailID))
                    .Concat(model.Details ?? new List<TransactionDetail>())
                    .ToList()
            };
            ValidateJournal(merged);

            var ok = await _transactionsRepository.UpdateAsync(model);
            if (ok)
                await _audit.LogAsync(AuditModules.Accounting, "JournalEdited", "Transaction", model.TransactionID,
                    $"Journal {existing.ReferenceNumber} edited", JournalAuditView(existing), JournalAuditView(model));
            return ok;
        }

        public async Task<bool> DeleteDetailByGroupIdandTrnsId(int groupId, int trnsId)
        {
            await EnsureEditableAsync(trnsId);
            return await _transactionsRepository.DeleteDetailByGroupIdandTrnsId(groupId, trnsId);
        }

        public async Task<bool> DeleteDetailAsync(long detailId)
        {
            return await _transactionsRepository.DeleteDetailAsync(detailId);
        }

        private async Task EnsureEditableAsync(long transactionId)
        {
            var existing = await _transactionsRepository.GetByIdAsync(transactionId);
            if (existing != null && !TransactionStatusRules.IsEditable(existing.Status))
                throw new InvalidOperationException($"A transaction in '{existing.Status}' status can not be edited.");
        }

        public async Task<decimal> GetTotalDebitByAccountIdAsync(int accountId)
        {
            return await _transactionsRepository.GetTotalDebitByAccountIdAsync(accountId);
        }

        public async Task<int> GetTransactionCountAsync(int projectId, int orgId)
        {
            return await _transactionsRepository.GetTransactionCountAsync(projectId, orgId);
        }

        public async Task<(List<Transaction> Items, int TotalCount)> GetFilteredAsync(
            string accountName,
            string projectName,
            string organizationName,
            string referenceNumber,
            decimal? minDebit,
            decimal? minCredit,
            string searchText,
            bool? isDebit,
            bool? isCredit,
            int pageNumber,
            int pageSize)
        {
            return await _transactionsRepository.GetFilteredAsync(
                accountName, projectName, organizationName, referenceNumber,
                minDebit, minCredit, searchText, isDebit, isCredit,
                pageNumber, pageSize);
        }

        public async Task<(List<Transaction> Items, int TotalCount)> GetFilteredListAsync(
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
            int pageNumber,
            int pageSize)
        {
            return await _transactionsRepository.GetFilteredListAsync(
                accountName, projectName, organizationName, referenceNumber,
                minDebit, minCredit, searchText, isDebit, isCredit,
                startDate, endDate, accountTypeId, headId,
                pageNumber, pageSize);
        }

        public async Task<(bool Success, string Message)> DeleteTransactionAsync(long transactionId, Guid updatedBy)
        {
            var existing = await _transactionsRepository.GetByIdAsync(transactionId);
            EnsureNotSystemJournal(existing);
            var result = await _transactionsRepository.DeleteTransactionAsync(transactionId, updatedBy);
            await _audit.LogAsync(AuditModules.Accounting, "JournalDeleted", "Transaction", transactionId,
                $"Delete journal {existing?.ReferenceNumber}: {result.Message}", JournalAuditView(existing), null, result.Success);
            return result;
        }

        #region Bulk

        public async Task<Guid> CreateBulkTransactionAsync(List<Transaction> transactions)
        {
            if (transactions == null || !transactions.Any())
                throw new InvalidOperationException("No transactions provided.");

            var errors = new List<string>();
            for (int i = 0; i < transactions.Count; i++)
            {
                try { ValidateJournal(transactions[i]); }
                catch (Exception ex) { errors.Add($"Transaction {i + 1}: {ex.Message}"); }
            }
            if (errors.Any())
                throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

            return await _transactionsRepository.CreateBulkTransactionAsync(transactions);
        }

        public async Task<bool> ProcessBulkImportAsync(List<BulkImportRow> rows)
        {
            if (rows == null || !rows.Any())
                throw new InvalidOperationException("No rows provided.");
            return await _transactionsRepository.ProcessBulkImportAsync(rows);
        }

        #endregion

        #region Approval

        public async Task<(List<Transaction> Items, int TotalCount)> GetPendingApprovalsAsync(int pageNumber, int pageSize)
        {
            return await _transactionsRepository.GetPendingApprovalsAsync(pageNumber, pageSize);
        }

        public async Task<bool> SubmitForApprovalAsync(long transactionId, Guid userId)
        {
            var existing = await _transactionsRepository.GetByIdAsync(transactionId);
            if (existing == null)
                throw new InvalidOperationException("Transaction not found.");
            if (!TransactionStatusRules.IsEditable(existing.Status))
                throw new InvalidOperationException($"Only Draft or Rejected transactions can be submitted (current status: {existing.Status}).");

            ValidateJournal(existing);
            var ok = await _transactionsRepository.SubmitForApprovalAsync(transactionId, userId);
            if (ok)
                await _audit.LogAsync(AuditModules.Accounting, "JournalSubmitted", "Transaction", transactionId, $"Journal {existing.ReferenceNumber} submitted for approval");
            return ok;
        }

        /// <summary>
        /// Journal maker-checker (Phase 3, decision D4): the user who created or submitted a journal can not approve
        /// or reject it. Applies to every role, SuperAdmin and OrgAdmin included; there is no bypass.
        /// </summary>
        private async Task EnsureCheckerIsNotMakerAsync(long transactionId, Guid userId, string verb)
        {
            var t = await _transactionsRepository.GetByIdAsync(transactionId);
            if (t == null)
                throw new InvalidOperationException("Transaction not found.");
            if (!t.CreatedBy.HasValue || t.CreatedBy.Value == Guid.Empty)
            {
                // the maker is unknown (older data), so maker-checker can not be proven: never approve / reject blindly
                await _audit.LogAsync(AuditModules.Accounting, "JournalMakerCheckerBlocked", "Transaction", transactionId,
                    $"Blocked: journal {t.ReferenceNumber} has no recorded creator and can not be {(verb.EndsWith("e") ? verb + "d" : verb + "ed")}", null, null, false);
                throw new InvalidOperationException($"Journal {t.ReferenceNumber} has no recorded creator, so maker-checker can not be verified and it can not be {(verb.EndsWith("e") ? verb + "d" : verb + "ed")}. " +
                    "An administrator must review it (Database script 06 lists such journals).");
            }
            var submittedBy = string.Equals(t.Status, "PendingApproval", StringComparison.OrdinalIgnoreCase) ? t.UpdatedBy : null;
            if ((t.CreatedBy.HasValue && t.CreatedBy.Value == userId) || (submittedBy.HasValue && submittedBy.Value == userId))
            {
                await _audit.LogAsync(AuditModules.Accounting, "JournalMakerCheckerBlocked", "Transaction", transactionId,
                    $"Blocked: the maker of journal {t.ReferenceNumber} tried to {verb} it", null, null, false);
                throw new InvalidOperationException($"Maker-checker: you created or submitted journal {t.ReferenceNumber}, so you can not {verb} it. Another approver must do this.");
            }
        }

        public async Task<bool> ApproveTransactionAsync(long transactionId, Guid userId, string comments = null)
        {
            await EnsureCheckerIsNotMakerAsync(transactionId, userId, "approve");
            var ok = await _transactionsRepository.ApproveTransactionAsync(transactionId, userId, comments);
            if (!ok)
                throw new InvalidOperationException("Only transactions pending approval can be approved.");
            await _audit.LogAsync(AuditModules.Accounting, "JournalApproved", "Transaction", transactionId, "Journal approved" + (string.IsNullOrWhiteSpace(comments) ? "" : ": " + comments));
            return true;
        }

        public async Task<bool> RejectTransactionAsync(long transactionId, Guid userId, string rejectionReason)
        {
            if (string.IsNullOrWhiteSpace(rejectionReason))
                throw new InvalidOperationException("Rejection reason is required.");

            await EnsureCheckerIsNotMakerAsync(transactionId, userId, "reject");
            var ok = await _transactionsRepository.RejectTransactionAsync(transactionId, rejectionReason, userId);
            if (!ok)
                throw new InvalidOperationException("Only transactions pending approval can be rejected.");
            await _audit.LogAsync(AuditModules.Accounting, "JournalRejected", "Transaction", transactionId, "Journal rejected: " + rejectionReason);
            return true;
        }

        #endregion

        #region Adjustments

        public async Task<Transaction> CreateReversalAsync(long originalTransactionId, string reason, Guid userId)
        {
            var original = await _transactionsRepository.GetByIdAsync(originalTransactionId);
            if (original == null)
                throw new InvalidOperationException("Original transaction not found.");
            if (!TransactionStatusRules.CanAdjust(original.Status))
                throw new InvalidOperationException($"A transaction in '{original.Status}' status can not be reversed.");
            EnsureNotSystemJournal(original);

            var reversal = new Transaction
            {
                OrganizationID = original.OrganizationID,
                ProjectID = original.ProjectID,
                TransactionDate = DateTime.Now,
                ReferenceNumber = Truncate($"REV-{original.ReferenceNumber}", 50),
                Description = Truncate($"Reversal of {original.ReferenceNumber}: {reason}", 255),
                Details = new List<TransactionDetail>(),
                CreatedBy = userId
            };

            // GetByIdAsync only returns active (not deleted) lines
            foreach (var detail in original.Details)
            {
                reversal.Details.Add(new TransactionDetail
                {
                    AccountID = detail.AccountID,
                    GroupID = detail.GroupID,
                    Debit = detail.Credit,  // Swap
                    Credit = detail.Debit,  // Swap
                    CreatedBy = userId
                });
            }

            ValidateJournal(reversal);

            var newId = await _transactionsRepository.CreateAdjustmentTransactionAsync(
                reversal, originalTransactionId, "Reversal", reason);

            await _audit.LogAsync(AuditModules.Accounting, "JournalReversed", "Transaction", originalTransactionId,
                $"Journal {original.ReferenceNumber} reversed by journal #{newId}: {reason}", JournalAuditView(original), JournalAuditView(reversal));
            return await _transactionsRepository.GetByIdAsync(newId);
        }

        /// <summary>
        /// Creates a correcting journal that moves every account from its original amount to the adjusted amount.
        /// The difference is calculated on the NET amount (debit - credit) of each account:
        /// a positive difference is posted as a debit, a negative difference as a credit.
        /// (Previously a reduced debit or a reduced credit was dropped, producing an unbalanced journal.)
        /// </summary>
        public async Task<Transaction> CreateCorrectionAsync(long originalTransactionId, string reason, List<AdjustmentDetail> corrections, Guid userId)
        {
            var original = await _transactionsRepository.GetByIdAsync(originalTransactionId);
            if (original == null)
                throw new InvalidOperationException("Original transaction not found.");
            if (!TransactionStatusRules.CanAdjust(original.Status))
                throw new InvalidOperationException($"A transaction in '{original.Status}' status can not be corrected.");
            EnsureNotSystemJournal(original);

            var adjustedDebit = corrections.Sum(c => c.AdjustedDebit);
            var adjustedCredit = corrections.Sum(c => c.AdjustedCredit);
            if (adjustedDebit != adjustedCredit)
                throw new InvalidOperationException($"The corrected journal is not balanced: debit {adjustedDebit:N2} <> credit {adjustedCredit:N2}.");

            var correction = new Transaction
            {
                OrganizationID = original.OrganizationID,
                ProjectID = original.ProjectID,
                TransactionDate = DateTime.Now,
                ReferenceNumber = Truncate($"COR-{original.ReferenceNumber}", 50),
                Description = Truncate($"Correction of {original.ReferenceNumber}: {reason}", 255),
                Details = new List<TransactionDetail>(),
                CreatedBy = userId
            };

            foreach (var group in corrections.GroupBy(c => c.AccountID))
            {
                var originalNet = group.Sum(c => c.OriginalDebit - c.OriginalCredit);
                var adjustedNet = group.Sum(c => c.AdjustedDebit - c.AdjustedCredit);
                var diff = Math.Round(adjustedNet - originalNet, 2);

                if (diff == 0) continue;

                correction.Details.Add(new TransactionDetail
                {
                    AccountID = group.Key,
                    GroupID = 1,
                    Debit = diff > 0 ? diff : 0,
                    Credit = diff < 0 ? -diff : 0,
                    CreatedBy = userId
                });
            }

            if (!correction.Details.Any())
                throw new InvalidOperationException("No corrections to apply.");

            ValidateJournal(correction);

            var newId = await _transactionsRepository.CreateAdjustmentTransactionAsync(
                correction, originalTransactionId, "Correction", reason);

            await _audit.LogAsync(AuditModules.Accounting, "JournalCorrected", "Transaction", originalTransactionId,
                $"Journal {original.ReferenceNumber} corrected by journal #{newId}: {reason}", JournalAuditView(original), JournalAuditView(correction));
            return await _transactionsRepository.GetByIdAsync(newId);
        }

        public async Task<List<AdjustmentDto>> GetAdjustmentsAsync(int pageNumber, int pageSize)
        {
            return await _transactionsRepository.GetAdjustmentsAsync(pageNumber, pageSize);
        }

        public async Task<int> GetAdjustmentsCountAsync()
        {
            return await _transactionsRepository.GetAdjustmentsCountAsync();
        }

        public async Task<bool> ProcessAdjustmentAsync(long adjustmentId)
        {
            return await _transactionsRepository.ProcessAdjustmentAsync(adjustmentId);
        }

        public async Task<List<AdjustmentDetail>> GetAdjustmentDetailsAsync(long adjustmentId)
        {
            return await _transactionsRepository.GetAdjustmentDetailsAsync(adjustmentId);
        }

        public async Task<(bool Success, string Message)> DeleteAdjustmentAsync(long adjustmentId)
        {
            return await _transactionsRepository.DeleteAdjustmentAsync(adjustmentId);
        }

        #endregion

        private static string Truncate(string value, int length)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= length ? value : value.Substring(0, length);
        }
    }
}
