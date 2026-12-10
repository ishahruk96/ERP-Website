using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface ITransactionsRepository
    {
        Task<List<Transaction>> GetAllAsync();
        Task<Transaction> GetByIdAsync(long id);
        Task<long> CreateAsync(Transaction model);
        Task<bool> UpdateAsync(Transaction model);
        Task<bool> DeleteDetailAsync(long detailId);
        Task<bool> DeleteDetailByGroupIdandTrnsId(int groupId, int trnsId);
        Task<decimal> GetTotalDebitByAccountIdAsync(int accountId);
        Task<(List<Transaction> Items, int TotalCount)> GetFilteredAsync(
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
                                                                int pageSize);
          Task<(List<Transaction> Items, int TotalCount)> GetFilteredListAsync(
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
                                                                int pageSize);

        Task<int> GetTransactionCountAsync(int projectId, int orgId);

        Task<(bool Success, string Message)> DeleteTransactionAsync(long transactionId, Guid updatedBy);


        // ERP.Data/Repositories/ITransactionsRepository.cs
        // Add these methods to the existing interface

        Task<Guid> CreateBulkTransactionAsync(List<Transaction> transactions);
        Task<bool> ProcessBulkImportAsync(List<BulkImportRow> rows);
        Task<(List<Transaction> Items, int TotalCount)> GetPendingApprovalsAsync(int pageNumber, int pageSize);
        Task<bool> SubmitForApprovalAsync(long transactionId, Guid submittedBy);
        Task<bool> ApproveTransactionAsync(long transactionId, Guid approvedBy, string comments = null);
        Task<bool> RejectTransactionAsync(long transactionId, string rejectionReason, Guid rejectedBy);
        Task<List<Transaction>> GetTransactionsForAdjustmentAsync(long originalTransactionId);
        Task<long> CreateAdjustmentTransactionAsync(Transaction transaction, long originalTransactionId, string adjustmentType, string reason);


        // NEW: Bulk Transaction
       // Task<Guid> CreateBulkTransactionAsync(List<Transaction> transactions);

        // NEW: Approval
       // Task<(List<Transaction> Items, int TotalCount)> GetPendingApprovalsAsync(int pageNumber, int pageSize);
        //Task<bool> SubmitForApprovalAsync(long transactionId, Guid submittedBy);
        //Task<bool> ApproveTransactionAsync(long transactionId, Guid approvedBy, string comments = null);
        //Task<bool> RejectTransactionAsync(long transactionId, string rejectionReason, Guid rejectedBy);

        // NEW: Adjustment/Reversal
        Task<List<AdjustmentDto>> GetAdjustmentsAsync(int pageNumber, int pageSize);
        Task<int> GetAdjustmentsCountAsync();
        Task<bool> ProcessAdjustmentAsync(long adjustmentId);
        Task<List<AdjustmentDetail>> GetAdjustmentDetailsAsync(long adjustmentId);
        Task<(bool Success, string Message)> DeleteAdjustmentAsync(long adjustmentId);
    }
}
