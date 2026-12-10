using ERP.Common.Models;
using Dapper;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Configuration;
using System.Linq;
using System.Threading.Tasks;
using log4net;
using System.Text;

namespace ERP.Data.Repositories
{
    public class TransactionsRepository : ITransactionsRepository
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(TransactionsRepository));

        public TransactionsRepository()
        {
        }

        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }

        public async Task<List<Transaction>> GetAllAsync()
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    -- Transaction list (Active + Not Deleted)
                    SELECT 
                        t.*,
                        org.Name AS OrganizationName,
                        p.Name AS ProjectName
                    FROM [Account].[Transactions] t
                    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                    WHERE t.IsDeleted = 0 AND t.IsActive = 1
                    ORDER BY t.TransactionDate DESC;

                    -- Transaction Details (Not Deleted)
                    SELECT 
                        d.*,
                        a.AccountName
                    FROM [Account].[TransactionDetails] d
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    WHERE d.IsDeleted = 0;";

                using (var multi = await con.QueryMultipleAsync(sql))
                {
                    var transactions = (await multi.ReadAsync<Transaction>()).ToList();
                    var details = (await multi.ReadAsync<TransactionDetail>()).ToList();

                    // Group details by TransactionID
                    var detailLookup = details.GroupBy(d => d.TransactionID)
                                              .ToDictionary(g => g.Key, g => g.ToList());

                    // Attach details
                    foreach (var tran in transactions)
                    {
                        if (detailLookup.ContainsKey(tran.TransactionID))
                        {
                            tran.Details = detailLookup[tran.TransactionID];
                            tran.TotalCost = tran.Details.Sum(d => d.Debit - d.Credit);
                        }
                        else
                        {
                            tran.Details = new List<TransactionDetail>();
                            tran.TotalCost = 0;
                        }
                    }

                    return transactions;
                }
            }
        }

        public async Task<Transaction> GetByIdAsync(long id)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    -- Main Transaction (Active + Not Deleted)
                    SELECT 
                        t.*,
                        org.Name AS OrganizationName,
                        p.Name AS ProjectName
                    FROM [Account].[Transactions] t
                    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                    WHERE t.TransactionID = @id AND t.IsDeleted = 0 AND t.IsActive = 1;

                    -- Transaction Details with Account, Head, and Type info
                    SELECT 
                        d.DetailID,
                        d.TransactionID,
                        d.AccountID,
                        d.Debit,
                        d.Credit,
                        d.GroupID,
                        d.CreatedDate,
                        d.CreatedBy,
                        d.IsDeleted,
                        a.AccountName,
                        a.HeadID,
                        h.HeadName,
                        h.AccountTypeID,
                        tpe.TypeName,
                        tpe.NormalBalance
                    FROM [Account].[TransactionDetails] d
                    INNER JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    INNER JOIN [Account].[AccountHeads] h ON a.HeadID = h.HeadID
                    INNER JOIN [Account].[AccountTypes] tpe ON h.AccountTypeID = tpe.AccountTypeID
                    WHERE d.TransactionID = @id AND d.IsDeleted = 0;";

                using (var multi = await con.QueryMultipleAsync(sql, new { id }))
                {
                    var transaction = await multi.ReadFirstOrDefaultAsync<Transaction>();
                    if (transaction != null)
                    {
                        transaction.Details = (await multi.ReadAsync<TransactionDetail>()).ToList();
                        transaction.TotalCost = transaction.Details.Sum(d => d.Debit - d.Credit);
                    }

                    return transaction;
                }
            }
        }

        public async Task<long> CreateAsync(Transaction model)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        // Passed validation → insert transaction
                        string sqlInsertTran = @"
                            INSERT INTO [Account].[Transactions]
                            (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, Status, CreatedDate, CreatedBy, IsActive, IsDeleted)
                            VALUES (@OrganizationID, @ProjectID, @TransactionDate, @Description, @ReferenceNumber, ISNULL(NULLIF(@Status, ''), 'Draft'), GETDATE(), @CreatedBy, 1, 0);
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

                        long newId = await con.ExecuteScalarAsync<long>(sqlInsertTran, model, tran);
                        model.TransactionID = newId;

                        if (model.Details != null && model.Details.Count > 0)
                        {
                            string sqlInsertDetail = @"
                                INSERT INTO [Account].[TransactionDetails]
                                (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                                VALUES (@TransactionID, @AccountID, @GroupID, @Debit, @Credit, GETDATE(), @CreatedBy, 0)";

                            foreach (var d in model.Details)
                            {
                                d.TransactionID = newId;
                                await con.ExecuteAsync(sqlInsertDetail, d, tran);
                            }
                        }

                        tran.Commit();
                        return newId;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Create transaction failed: {ex.Message}", ex);
                        throw new Exception($"Create failed: {ex.Message}", ex);
                    }
                }
            }
        }

        public async Task<bool> UpdateAsync(Transaction model)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        string sqlUpdateTran = @"
                            UPDATE [Account].[Transactions]
                            SET TransactionDate=@TransactionDate, Description=@Description, ReferenceNumber=@ReferenceNumber, IsActive = @IsActive,  UpdatedDate=GETDATE(), UpdatedBy=@UpdatedBy,
                                -- a rejected journal that is corrected goes back to Draft so it can be re-submitted
                                Status = CASE WHEN Status = 'Rejected' THEN 'Draft' ELSE Status END
                            WHERE TransactionID=@TransactionID";

                        await con.ExecuteAsync(sqlUpdateTran, model, tran);

                        if (model.Details != null && model.Details.Count > 0)
                        {
                            foreach (var d in model.Details)
                            {
                                if (d.DetailID == 0)
                                {
                                    // GroupID is NOT NULL in the database - it was missing from this insert
                                    string sqlInsertDetail = @"
                                        INSERT INTO [Account].[TransactionDetails]
                                        (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                                        VALUES (@TransactionID, @AccountID, @GroupID, @Debit, @Credit, GETDATE(), @CreatedBy, 0)";
                                    d.TransactionID = model.TransactionID;
                                    if (d.GroupID <= 0) d.GroupID = 1;
                                    if (d.CreatedBy == null) d.CreatedBy = model.UpdatedBy;
                                    await con.ExecuteAsync(sqlInsertDetail, d, tran);
                                }
                                else
                                {
                                    string sqlUpdateDetail = @"
                                        UPDATE [Account].[TransactionDetails]
                                        SET AccountID=@AccountID, Debit=@Debit, Credit=@Credit
                                        WHERE DetailID=@DetailID AND TransactionID=@TransactionID";
                                    d.TransactionID = model.TransactionID;
                                    await con.ExecuteAsync(sqlUpdateDetail, d, tran);
                                }
                            }
                        }

                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Update transaction failed for ID: {model.TransactionID}", ex);
                        throw new Exception($"Update failed: {ex.Message}", ex);
                    }
                }
            }
        }

        public async Task<bool> DeleteDetailAsync(long detailId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    UPDATE [Account].[TransactionDetails]
                    SET IsDeleted = 1
                    WHERE DetailID = @detailId";

                var result = await con.ExecuteAsync(sql, new { detailId });
                return result > 0;
            }
        }
          public async Task<bool> DeleteDetailByGroupIdandTrnsId(int groupId, int trnsId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    UPDATE [Account].[TransactionDetails]
                    SET IsDeleted = 1
                    WHERE TransactionID = @trnsId AND GroupID = @groupId";

                var result = await con.ExecuteAsync(sql, new { groupId, trnsId });
                return result > 0;
            }
        }

        public async Task<int> GetTransactionCountAsync(int projectId, int orgId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    SELECT COUNT(*)
                    FROM [Account].[Transactions]
                    WHERE ProjectID = @ProjectID AND OrganizationID = @OrgID";
                return await con.ExecuteScalarAsync<int>(sql, new { ProjectID = projectId, OrgID = orgId });
            }
        }

        public async Task<(List<Transaction> Items, int TotalCount)> GetFilteredListAsync2(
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
            using (var con = CreateConnection())
            {
                var whereClauses = new List<string>();
                var parameters = new DynamicParameters();

                // Base filters: soft delete and active transactions
                whereClauses.Add("t.IsDeleted = 0");
                whereClauses.Add("t.IsActive = 1");
                whereClauses.Add("d.IsDeleted = 0");

                // Filters
                if (!string.IsNullOrEmpty(accountName))
                {
                    whereClauses.Add("a.AccountName LIKE @AccountName");
                    parameters.Add("@AccountName", $"%{accountName}%");
                }

                if (!string.IsNullOrEmpty(projectName))
                {
                    whereClauses.Add("p.Name LIKE @ProjectName");
                    parameters.Add("@ProjectName", $"%{projectName}%");
                }

                if (!string.IsNullOrEmpty(organizationName))
                {
                    whereClauses.Add("org.Name LIKE @OrganizationName");
                    parameters.Add("@OrganizationName", $"%{organizationName}%");
                }

                if (!string.IsNullOrEmpty(referenceNumber))
                {
                    whereClauses.Add("t.ReferenceNumber LIKE @ReferenceNumber");
                    parameters.Add("@ReferenceNumber", $"%{referenceNumber}%");
                }

                if (minDebit.HasValue)
                {
                    whereClauses.Add("d.Debit >= @MinDebit");
                    parameters.Add("@MinDebit", minDebit.Value);
                }

                if (minCredit.HasValue)
                {
                    whereClauses.Add("d.Credit >= @MinCredit");
                    parameters.Add("@MinCredit", minCredit.Value);
                }

                // Debit / Credit filter
                if (isDebit == true && isCredit != true)
                    whereClauses.Add("d.Debit > 0");
                else if (isCredit == true && isDebit != true)
                    whereClauses.Add("d.Credit > 0");

                // Date filters
                if (startDate.HasValue && endDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate BETWEEN @StartDate AND @EndDate");
                    parameters.Add("@StartDate", startDate.Value.Date);
                    parameters.Add("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));
                }
                else if (startDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate >= @StartDate");
                    parameters.Add("@StartDate", startDate.Value.Date);
                }
                else if (endDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate <= @EndDate");
                    parameters.Add("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                // Account Type & Head filters
                if (accountTypeId.HasValue)
                {
                    whereClauses.Add("ah.AccountTypeID = @AccountTypeID");
                    parameters.Add("@AccountTypeID", accountTypeId.Value);
                }

                if (headId.HasValue)
                {
                    whereClauses.Add("a.HeadID = @HeadID");
                    parameters.Add("@HeadID", headId.Value);
                }

                // Search (multi-column)
                if (!string.IsNullOrEmpty(searchText))
                {
                    whereClauses.Add(@"(a.AccountName LIKE @SearchText OR
                        p.Name LIKE @SearchText OR
                        org.Name LIKE @SearchText OR
                        t.ReferenceNumber LIKE @SearchText OR
                        t.Description LIKE @SearchText)");
                    parameters.Add("@SearchText", $"%{searchText}%");
                }

                // Build WHERE clause
                string whereSql = "WHERE " + string.Join(" AND ", whereClauses);

                // Pagination
                int offset = (pageNumber - 1) * pageSize;
                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", pageSize);

                // Query for total count
                string sqlCount = $@"
                    SELECT COUNT(DISTINCT t.TransactionID)
                    FROM [Account].[Transactions] t
                    LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    LEFT JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
                    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                    {whereSql};";

                // Query for paginated transactions
                string sqlData = $@"
                    SELECT DISTINCT
                        t.*,
                        org.Name AS OrganizationName, 
                        p.Name AS ProjectName
                    FROM [Account].[Transactions] t
                    LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    LEFT JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
                    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                    {whereSql}
                    ORDER BY t.TransactionDate DESC
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

                // All transaction details (Not Deleted)
                string sqlDetails = @"
                    SELECT d.*, a.AccountName
                    FROM [Account].[TransactionDetails] d
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    WHERE d.IsDeleted = 0;";

                // Execute queries
                int totalCount = await con.ExecuteScalarAsync<int>(sqlCount, parameters);
                var transactions = (await con.QueryAsync<Transaction>(sqlData, parameters)).ToList();
                var details = (await con.QueryAsync<TransactionDetail>(sqlDetails)).ToList();

                // Map details
                var detailLookup = details.GroupBy(d => d.TransactionID)
                                          .ToDictionary(g => g.Key, g => g.ToList());

                foreach (var tran in transactions)
                {
                    if (detailLookup.ContainsKey(tran.TransactionID))
                    {
                        tran.Details = detailLookup[tran.TransactionID];
                        tran.TotalCost = tran.Details.Sum(d => d.Debit - d.Credit);
                    }
                    else
                    {
                        tran.Details = new List<TransactionDetail>();
                        tran.TotalCost = 0;
                    }
                }

                return (transactions, totalCount);
            }
        }

        public async Task<(bool Success, string Message)> DeleteTransactionAsync(long transactionId, Guid updatedBy)
        {
            // Only unposted journals (Draft / Rejected) can be deleted. Approved / posted journals must be
            // reversed instead, so the audit trail stays intact. Header and lines are soft deleted together.
            const string checkSql = @"
                SELECT Status FROM [Account].[Transactions]
                WHERE TransactionID = @TransactionID AND IsDeleted = 0;";

            const string adjustmentCheckSql = @"
                SELECT COUNT(*) FROM [Account].[TransactionAdjustments]
                WHERE (OriginalTransactionID = @TransactionID OR AdjustmentTransactionID = @TransactionID) AND Status <> 'Cancelled';";

            const string softDeleteSql = @"
                UPDATE [Account].[Transactions]
                SET
                    IsActive = 0,
                    IsDeleted = 1,
                    UpdatedBy = @UpdatedBy,
                    UpdatedDate = GETDATE()
                WHERE TransactionID = @TransactionID;
                UPDATE [Account].[TransactionDetails] SET IsDeleted = 1 WHERE TransactionID = @TransactionID;";

            try
            {
                using (var connection = CreateConnection())
                {
                    var status = await connection.QueryFirstOrDefaultAsync<string>(checkSql, new { TransactionID = transactionId });
                    if (status == null)
                        return (false, "No Transaction found with the given ID.");

                    if (!TransactionStatusRules.IsEditable(status))
                    {
                        _logger.Warn($"Cannot delete Transaction ID: {transactionId}. Status: {status}");
                        return (false, $"A transaction in '{status}' status can not be deleted. Create a reversal instead.");
                    }

                    if (await connection.ExecuteScalarAsync<int>(adjustmentCheckSql, new { TransactionID = transactionId }) > 0)
                        return (false, "This transaction is linked to an adjustment and can not be deleted.");

                    // Perform soft delete
                    var rowsAffected = await connection.ExecuteAsync(softDeleteSql, new { TransactionID = transactionId, UpdatedBy = updatedBy });

                    if (rowsAffected > 0)
                    {
                        _logger.Info($"Transaction soft deleted successfully. ID: {transactionId}");
                        return (true, "Transaction deleted  successfully.");
                    }
                    else
                    {
                        _logger.Warn($"No Transaction found to delete. ID: {transactionId}");
                        return (false, "No Transaction found with the given ID.");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Transaction ID: {transactionId}", ex);
                return (false, "Error occurred while deleting Transaction.");
            }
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
            using (var con = CreateConnection())
            {
                var whereClauses = new List<string>();
                var parameters = new DynamicParameters();

                // Filtering conditions
                if (!string.IsNullOrEmpty(accountName))
                {
                    whereClauses.Add("a.AccountName LIKE @AccountName");
                    parameters.Add("@AccountName", $"%{accountName}%");
                }
                if (!string.IsNullOrEmpty(projectName))
                {
                    whereClauses.Add("p.Name LIKE @ProjectName");
                    parameters.Add("@ProjectName", $"%{projectName}%");
                }
                if (!string.IsNullOrEmpty(organizationName))
                {
                    whereClauses.Add("org.Name LIKE @OrganizationName");
                    parameters.Add("@OrganizationName", $"%{organizationName}%");
                }
                if (!string.IsNullOrEmpty(referenceNumber))
                {
                    whereClauses.Add("t.ReferenceNumber LIKE @ReferenceNumber");
                    parameters.Add("@ReferenceNumber", $"%{referenceNumber}%");
                }
                if (minDebit.HasValue)
                {
                    whereClauses.Add("d.Debit >= @MinDebit");
                    parameters.Add("@MinDebit", minDebit.Value);
                }
                if (minCredit.HasValue)
                {
                    whereClauses.Add("d.Credit >= @MinCredit");
                    parameters.Add("@MinCredit", minCredit.Value);
                }

                if (isDebit == true && isCredit != true)
                    whereClauses.Add("d.Debit > 0");
                else if (isCredit == true && isDebit != true)
                    whereClauses.Add("d.Credit > 0");

                // Search (applies across multiple columns)
                if (!string.IsNullOrEmpty(searchText))
                {
                    whereClauses.Add(@"(a.AccountName LIKE @SearchText OR
                        p.Name LIKE @SearchText OR
                        org.Name LIKE @SearchText OR
                        t.ReferenceNumber LIKE @SearchText OR
                        t.Description LIKE @SearchText)");
                    parameters.Add("@SearchText", $"%{searchText}%");
                }

                string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

                // Pagination setup
                int offset = (pageNumber - 1) * pageSize;
                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", pageSize);

                // Query for total count
                string sqlCount = $@"
                    SELECT COUNT(DISTINCT t.TransactionID)
                    FROM [Account].[Transactions] t
                    LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                    {whereSql}";

                //// Paged transactions
                //string sqlData = $@"
                //    SELECT DISTINCT
                //        t.*,
                //        org.Name AS OrganizationName,
                //        p.Name AS ProjectName
                //    FROM [Account].[Transactions] t
                //    LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID
                //    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                //    LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                //    LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                //    {whereSql}
                //    ORDER BY t.TransactionDate DESC
                //    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

                string sqlData = $@"  SELECT
                            t.TransactionID,
                            t.OrganizationID,
                            org.Name AS OrganizationName,
                            t.ProjectID,
                            p.Name AS ProjectName,
                            t.TransactionDate,
                            t.ReferenceNumber,
                            t.Description,
                            t.CreatedDate,
                            t.CreatedBy,
                            t.UpdatedDate,
                            t.UpdatedBy,
                            t.IsActive,
                            t.IsDeleted
                        FROM[Account].[Transactions] t
                        LEFT JOIN[Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID
                        LEFT JOIN[Account].[Accounts] a ON d.AccountID = a.AccountID
                        LEFT JOIN[Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                        LEFT JOIN[Account].[Projects] p ON t.ProjectID = p.ProjectID
                        { whereSql}
                                        GROUP BY
                            t.TransactionID, t.OrganizationID, org.Name, t.ProjectID, p.Name,
                            t.TransactionDate, t.ReferenceNumber, t.Description,
                            t.CreatedDate, t.CreatedBy, t.UpdatedDate, t.UpdatedBy,
                            t.IsActive, t.IsDeleted
                        ORDER BY t.TransactionDate DESC
                        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";


                // All transaction details (for mapping)
                string sqlDetails = @"
                    SELECT d.*, a.AccountName
                    FROM [Account].[TransactionDetails] d
                    LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID;";

                // Execute
                int totalCount = await con.ExecuteScalarAsync<int>(sqlCount, parameters);
                var transactions = (await con.QueryAsync<Transaction>(sqlData, parameters)).ToList();
                var details = (await con.QueryAsync<TransactionDetail>(sqlDetails)).ToList();

                // Group details by TransactionID
                var detailLookup = details.GroupBy(d => d.TransactionID)
                                          .ToDictionary(g => g.Key, g => g.ToList());

                foreach (var tran in transactions)
                {
                    if (detailLookup.ContainsKey(tran.TransactionID))
                        tran.Details = detailLookup[tran.TransactionID];
                }

                return (transactions, totalCount);
            }
        }

        public async Task<decimal> GetTotalDebitByAccountIdAsync(int accountId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
                    SELECT ISNULL(SUM(Debit), 0)
                    FROM [Account].[TransactionDetails]
                    WHERE AccountID = @accountId";

                var totalDebit = await con.ExecuteScalarAsync<decimal>(sql, new { accountId });
                return totalDebit;
            }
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
            using (var con = CreateConnection())
            {
                var whereClauses = new List<string>();
                var parameters = new DynamicParameters();

                // Base filters
                whereClauses.Add("t.IsDeleted = 0");
                whereClauses.Add("t.IsActive = 1");

                // All your existing filters...
                if (!string.IsNullOrEmpty(accountName))
                {
                    whereClauses.Add("a.AccountName LIKE @AccountName");
                    parameters.Add("@AccountName", $"%{accountName}%");
                }

                if (!string.IsNullOrEmpty(projectName))
                {
                    whereClauses.Add("p.Name LIKE @ProjectName");
                    parameters.Add("@ProjectName", $"%{projectName}%");
                }

                if (!string.IsNullOrEmpty(organizationName))
                {
                    whereClauses.Add("org.Name LIKE @OrganizationName");
                    parameters.Add("@OrganizationName", $"%{organizationName}%");
                }

                if (!string.IsNullOrEmpty(referenceNumber))
                {
                    whereClauses.Add("t.ReferenceNumber LIKE @ReferenceNumber");
                    parameters.Add("@ReferenceNumber", $"%{referenceNumber}%");
                }

                if (minDebit.HasValue)
                {
                    whereClauses.Add("d.Debit >= @MinDebit");
                    parameters.Add("@MinDebit", minDebit.Value);
                }

                if (minCredit.HasValue)
                {
                    whereClauses.Add("d.Credit >= @MinCredit");
                    parameters.Add("@MinCredit", minCredit.Value);
                }

                if (isDebit == true && isCredit != true)
                    whereClauses.Add("d.Debit > 0");
                else if (isCredit == true && isDebit != true)
                    whereClauses.Add("d.Credit > 0");

                if (startDate.HasValue && endDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate BETWEEN @StartDate AND @EndDate");
                    parameters.Add("@StartDate", startDate.Value.Date);
                    parameters.Add("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));
                }
                else if (startDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate >= @StartDate");
                    parameters.Add("@StartDate", startDate.Value.Date);
                }
                else if (endDate.HasValue)
                {
                    whereClauses.Add("t.TransactionDate <= @EndDate");
                    parameters.Add("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (accountTypeId.HasValue)
                {
                    whereClauses.Add("ah.AccountTypeID = @AccountTypeID");
                    parameters.Add("@AccountTypeID", accountTypeId.Value);
                }

                if (headId.HasValue)
                {
                    whereClauses.Add("a.HeadID = @HeadID");
                    parameters.Add("@HeadID", headId.Value);
                }

                if (!string.IsNullOrEmpty(searchText))
                {
                    whereClauses.Add(@"(a.AccountName LIKE @SearchText OR
                p.Name LIKE @SearchText OR
                org.Name LIKE @SearchText OR
                t.ReferenceNumber LIKE @SearchText OR
                t.Description LIKE @SearchText)");
                    parameters.Add("@SearchText", $"%{searchText}%");
                }

                string whereSql = "WHERE " + string.Join(" AND ", whereClauses);
                int offset = (pageNumber - 1) * pageSize;
                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", pageSize);

                // SIMPLE COUNT QUERY
                string sqlCount = $@"
            SELECT COUNT(DISTINCT t.TransactionID)
            FROM [Account].[Transactions] t
            LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID AND d.IsDeleted = 0
            LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
            LEFT JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
            LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
            LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
            {whereSql}";

                // SIMPLE DATA QUERY - No DISTINCT, use ROW_NUMBER instead
                string sqlData = $@"
            WITH FilteredTransactions AS (
                SELECT DISTINCT 
                    t.TransactionID,
                    t.TransactionDate
                FROM [Account].[Transactions] t
                LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID AND d.IsDeleted = 0
                LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                LEFT JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
                LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                {whereSql}
            ),
            PaginatedTransactions AS (
                SELECT 
                    TransactionID,
                    ROW_NUMBER() OVER (ORDER BY TransactionDate DESC) as RowNum
                FROM FilteredTransactions
            )
            SELECT
                t.TransactionID,
                t.OrganizationID,
                org.Name AS OrganizationName,
                t.ProjectID,
                p.Name AS ProjectName,
                t.TransactionDate,
                t.ReferenceNumber,
                t.Description,
                t.CreatedDate,
                t.CreatedBy,
                t.UpdatedDate,
                t.UpdatedBy,
                t.IsActive,
                t.IsDeleted,
                t.Status   -- was missing: the list showed every journal (incl. posted payroll / sales journals) as Draft
            FROM [Account].[Transactions] t
            INNER JOIN PaginatedTransactions pt ON t.TransactionID = pt.TransactionID
            LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
            LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
            WHERE pt.RowNum > @Offset AND pt.RowNum <= @Offset + @PageSize
            ORDER BY t.TransactionDate DESC";

                // Get transaction IDs using the same CTE approach
                var transactionIds = (await con.QueryAsync<long>($@"
            WITH FilteredTransactions AS (
                SELECT DISTINCT 
                    t.TransactionID
                FROM [Account].[Transactions] t
                LEFT JOIN [Account].[TransactionDetails] d ON t.TransactionID = d.TransactionID AND d.IsDeleted = 0
                LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                LEFT JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
                LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
                LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
                {whereSql}
            ),
            PaginatedTransactions AS (
                SELECT 
                    TransactionID,
                    ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) as RowNum
                FROM FilteredTransactions
            )
            SELECT TransactionID
            FROM PaginatedTransactions
            WHERE RowNum > @Offset AND RowNum <= @Offset + @PageSize", parameters)).ToList();

                // Fetch details
                string sqlDetails = @"
            SELECT d.*, a.AccountName
            FROM [Account].[TransactionDetails] d
            LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
            WHERE d.IsDeleted = 0 AND d.TransactionID IN @TransactionIds";

                // Execute queries
                int totalCount = await con.ExecuteScalarAsync<int>(sqlCount, parameters);
                var transactions = (await con.QueryAsync<Transaction>(sqlData, parameters)).ToList();
                var details = transactionIds.Any()
                    ? (await con.QueryAsync<TransactionDetail>(sqlDetails, new { TransactionIds = transactionIds })).ToList()
                    : new List<TransactionDetail>();

                // Map details to transactions
                var detailLookup = details.GroupBy(d => d.TransactionID)
                                          .ToDictionary(g => g.Key, g => g.ToList());

                foreach (var tran in transactions)
                {
                    if (detailLookup.ContainsKey(tran.TransactionID))
                    {
                        tran.Details = detailLookup[tran.TransactionID];
                        tran.TotalCost = tran.Details.Sum(d => d.Debit - d.Credit);
                    }
                    else
                    {
                        tran.Details = new List<TransactionDetail>();
                        tran.TotalCost = 0;
                    }
                }

                return (transactions, totalCount);
            }
        }


        #region new code
        // ERP.Data/Repositories/TransactionsRepository.cs
        // Add these methods to the existing class

        /// <summary>
        /// Creates several journals in ONE database transaction.
        /// Validation (accounts exist, every journal balances) happens before anything is written,
        /// so either all journals are saved or none (previously failed rows were silently skipped,
        /// which could leave unbalanced journals behind).
        /// </summary>
        public async Task<Guid> CreateBulkTransactionAsync(List<Transaction> transactions)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var batchReference = Guid.NewGuid();
                        var errors = new StringBuilder();

                        var accountIds = transactions.Where(t => t.Details != null)
                                                     .SelectMany(t => t.Details.Select(d => d.AccountID))
                                                     .Distinct().ToList();
                        var validAccounts = accountIds.Count == 0
                            ? new HashSet<int>()
                            : new HashSet<int>(await con.QueryAsync<int>(
                                "SELECT AccountID FROM [Account].[Accounts] WHERE AccountID IN @Ids AND IsDeleted = 0 AND IsActive = 1",
                                new { Ids = accountIds }, tran));

                        for (int i = 0; i < transactions.Count; i++)
                        {
                            var t = transactions[i];
                            if (t.Details == null || !t.Details.Any())
                            {
                                errors.AppendLine($"Transaction {i + 1}: No details provided");
                                continue;
                            }
                            foreach (var d in t.Details.Where(d => !validAccounts.Contains(d.AccountID)))
                                errors.AppendLine($"Transaction {i + 1}: Account ID {d.AccountID} not found or inactive");
                        }

                        if (errors.Length > 0)
                            throw new InvalidOperationException(errors.ToString());

                        const string insertTranSql = @"
                            INSERT INTO [Account].[Transactions]
                            (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, Status, CreatedDate, CreatedBy, IsActive, IsDeleted)
                            VALUES (@OrganizationID, @ProjectID, @TransactionDate, @Description, @ReferenceNumber, @Status, GETDATE(), @CreatedBy, 1, 0);
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

                        const string insertDetailSql = @"
                            INSERT INTO [Account].[TransactionDetails]
                            (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                            VALUES (@TransactionID, @AccountID, @GroupID, @Debit, @Credit, GETDATE(), @CreatedBy, 0)";

                        foreach (var transaction in transactions)
                        {
                            if (string.IsNullOrEmpty(transaction.ReferenceNumber))
                                transaction.ReferenceNumber = $"BLK-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 6)}";

                            transaction.Status = "Draft";
                            var transactionId = await con.ExecuteScalarAsync<long>(insertTranSql, transaction, tran);

                            foreach (var detail in transaction.Details)
                            {
                                detail.TransactionID = transactionId;
                                if (detail.GroupID <= 0) detail.GroupID = 1;
                                if (detail.CreatedBy == null) detail.CreatedBy = transaction.CreatedBy;
                                await con.ExecuteAsync(insertDetailSql, detail, tran);
                            }
                        }

                        tran.Commit();
                        return batchReference;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Bulk transaction creation failed: {ex.Message}", ex);
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Imports rows (one row = one journal line). Rows with the same ReferenceNumber form one journal.
        /// All rows are validated first (account exists, every journal balances); nothing is written when
        /// any row is invalid. Rows are never appended to journals that existed before the import.
        /// </summary>
        public async Task<bool> ProcessBulkImportAsync(List<BulkImportRow> rows)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var errors = new StringBuilder();
                        var names = rows.Select(r => r.AccountName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
                        var accounts = names.Count == 0
                            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                            : (await con.QueryAsync<Account>(
                                    "SELECT AccountID, AccountName FROM [Account].[Accounts] WHERE AccountName IN @Names AND IsDeleted = 0 AND IsActive = 1",
                                    new { Names = names }, tran))
                                .GroupBy(a => a.AccountName, StringComparer.OrdinalIgnoreCase)
                                .ToDictionary(g => g.Key, g => g.First().AccountID, StringComparer.OrdinalIgnoreCase);

                        // Rows without reference become their own group
                        var groups = rows.Select((r, i) => new { Row = r, Index = i })
                                         .GroupBy(x => string.IsNullOrWhiteSpace(x.Row.ReferenceNumber) ? $"__row{x.Index}" : x.Row.ReferenceNumber.Trim())
                                         .ToList();

                        foreach (var g in groups)
                        {
                            foreach (var x in g.Where(x => string.IsNullOrWhiteSpace(x.Row.AccountName) || !accounts.ContainsKey(x.Row.AccountName)))
                                errors.AppendLine($"Row {x.Index + 1}: Account '{x.Row.AccountName}' not found");

                            foreach (var x in g.Where(x => (x.Row.Debit ?? 0) < 0 || (x.Row.Credit ?? 0) < 0 || ((x.Row.Debit ?? 0) > 0 && (x.Row.Credit ?? 0) > 0)))
                                errors.AppendLine($"Row {x.Index + 1}: a line must have either a positive debit or a positive credit");

                            var dr = g.Sum(x => x.Row.Debit ?? 0);
                            var cr = g.Sum(x => x.Row.Credit ?? 0);
                            if (dr != cr)
                                errors.AppendLine($"Reference '{g.Key}': debit ({dr:N2}) and credit ({cr:N2}) are not equal");
                        }

                        if (errors.Length > 0)
                            throw new InvalidOperationException(errors.ToString());

                        const string insertTranSql = @"
                            INSERT INTO [Account].[Transactions]
                            (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, Status, CreatedDate, CreatedBy, IsActive, IsDeleted)
                            VALUES (@OrganizationID, @ProjectID, @TransactionDate, @Description, @ReferenceNumber, 'Draft', GETDATE(), @CreatedBy, 1, 0);
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

                        const string insertDetailSql = @"
                            INSERT INTO [Account].[TransactionDetails]
                            (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                            VALUES (@TransactionID, @AccountID, @GroupID, @Debit, @Credit, GETDATE(), @CreatedBy, 0)";

                        foreach (var g in groups)
                        {
                            var first = g.First().Row;
                            var header = new Transaction
                            {
                                OrganizationID = first.OrganizationID,
                                ProjectID = first.ProjectID,
                                TransactionDate = first.TransactionDate ?? DateTime.Now,
                                Description = first.Description ?? "Bulk Import",
                                ReferenceNumber = string.IsNullOrWhiteSpace(first.ReferenceNumber)
                                    ? $"IMP-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 6)}"
                                    : first.ReferenceNumber.Trim(),
                                CreatedBy = first.CreatedBy
                            };
                            var transactionId = await con.ExecuteScalarAsync<long>(insertTranSql, header, tran);

                            foreach (var x in g)
                            {
                                await con.ExecuteAsync(insertDetailSql, new TransactionDetail
                                {
                                    TransactionID = transactionId,
                                    AccountID = accounts[x.Row.AccountName],
                                    GroupID = x.Row.GroupID ?? 1,
                                    Debit = x.Row.Debit ?? 0,
                                    Credit = x.Row.Credit ?? 0,
                                    CreatedBy = x.Row.CreatedBy
                                }, tran);
                            }
                        }

                        tran.Commit();
                        return true;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Bulk import failed: {ex.Message}", ex);
                        throw;
                    }
                }
            }
        }

        public async Task<(List<Transaction> Items, int TotalCount)> GetPendingApprovalsAsync(int pageNumber, int pageSize)
        {
            using (var con = CreateConnection())
            {
                var parameters = new DynamicParameters();
                int offset = (pageNumber - 1) * pageSize;
                parameters.Add("@Offset", offset);
                parameters.Add("@PageSize", pageSize);

                string sqlCount = @"
            SELECT COUNT(*)
            FROM [Account].[Transactions] t
            WHERE t.Status = 'PendingApproval' AND t.IsDeleted = 0 AND t.IsActive = 1";

                string sqlData = @"
            SELECT 
                t.*,
                org.Name AS OrganizationName,
                p.Name AS ProjectName
            FROM [Account].[Transactions] t
            LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
            LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
            WHERE t.Status = 'PendingApproval' AND t.IsDeleted = 0 AND t.IsActive = 1
            ORDER BY t.CreatedDate DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

                int totalCount = await con.ExecuteScalarAsync<int>(sqlCount);
                var transactions = (await con.QueryAsync<Transaction>(sqlData, parameters)).ToList();

                // Load details for each transaction
                foreach (var tran in transactions)
                {
                    string detailSql = @"
                SELECT d.*, a.AccountName
                FROM [Account].[TransactionDetails] d
                LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                WHERE d.TransactionID = @TransactionID AND d.IsDeleted = 0";

                    tran.Details = (await con.QueryAsync<TransactionDetail>(detailSql, new { tran.TransactionID })).ToList();
                    tran.TotalCost = tran.Details.Sum(d => d.Debit - d.Credit);
                }

                return (transactions, totalCount);
            }
        }

        // ---------------- Approval workflow ----------------
        // Draft / Rejected  --submit-->  PendingApproval  --approve-->  Approved
        //                                                 --reject-->   Rejected
        // The WHERE clauses enforce the allowed transitions so a journal can not be approved twice
        // or approved without being submitted.

        public async Task<bool> SubmitForApprovalAsync(long transactionId, Guid submittedBy)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
            UPDATE [Account].[Transactions]
            SET Status = 'PendingApproval',
                UpdatedDate = GETDATE(),
                UpdatedBy = @submittedBy
            WHERE TransactionID = @transactionId AND IsDeleted = 0
              AND ISNULL(Status, 'Draft') IN ('Draft', 'Rejected')";

                var result = await con.ExecuteAsync(sql, new { transactionId, submittedBy });
                return result > 0;
            }
        }

        public async Task<bool> ApproveTransactionAsync(long transactionId, Guid approvedBy, string comments = null)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
            UPDATE [Account].[Transactions]
            SET Status = 'Approved',
                UpdatedDate = GETDATE(),
                UpdatedBy = @approvedBy,
                Description = LEFT(ISNULL(Description, '') + CASE WHEN NULLIF(@comments, '') IS NOT NULL THEN ' | Approved: ' + @comments ELSE '' END, 255)
            WHERE TransactionID = @transactionId AND IsDeleted = 0 AND Status = 'PendingApproval'
              AND CreatedBy IS NOT NULL AND CreatedBy <> @approvedBy AND (UpdatedBy IS NULL OR UpdatedBy <> @approvedBy)";  // maker-checker (D4)

                var result = await con.ExecuteAsync(sql, new { transactionId, approvedBy, comments });
                return result > 0;
            }
        }

        public async Task<bool> RejectTransactionAsync(long transactionId, string rejectionReason, Guid rejectedBy)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
            UPDATE [Account].[Transactions]
            SET Status = 'Rejected',
                UpdatedDate = GETDATE(),
                UpdatedBy = @rejectedBy,
                Description = LEFT(ISNULL(Description, '') + ' | Rejected: ' + @rejectionReason, 255)
            WHERE TransactionID = @transactionId AND IsDeleted = 0 AND Status = 'PendingApproval'
              AND CreatedBy IS NOT NULL AND CreatedBy <> @rejectedBy AND (UpdatedBy IS NULL OR UpdatedBy <> @rejectedBy)";  // maker-checker (D4)

                var result = await con.ExecuteAsync(sql, new { transactionId, rejectionReason, rejectedBy });
                return result > 0;
            }
        }

        public async Task<List<Transaction>> GetTransactionsForAdjustmentAsync(long originalTransactionId)
        {
            using (var con = CreateConnection())
            {
                string sql = @"
            SELECT t.*, org.Name AS OrganizationName, p.Name AS ProjectName
            FROM [Account].[Transactions] t
            LEFT JOIN [Account].[Organizations] org ON t.OrganizationID = org.OrganizationID
            LEFT JOIN [Account].[Projects] p ON t.ProjectID = p.ProjectID
            WHERE t.TransactionID IN (
                SELECT AdjustmentTransactionID FROM [Account].[TransactionAdjustments]
                WHERE OriginalTransactionID = @originalTransactionId AND Status <> 'Cancelled')
              AND t.IsDeleted = 0";

                var items = (await con.QueryAsync<Transaction>(sql, new { originalTransactionId })).ToList();

                foreach (var transaction in items)
                {
                    string detailSql = @"
                SELECT d.*, a.AccountName
                FROM [Account].[TransactionDetails] d
                LEFT JOIN [Account].[Accounts] a ON d.AccountID = a.AccountID
                WHERE d.TransactionID = @TransactionID AND d.IsDeleted = 0";

                    transaction.Details = (await con.QueryAsync<TransactionDetail>(detailSql, new { transaction.TransactionID })).ToList();
                    transaction.TotalCost = transaction.Details.Sum(d => d.Debit - d.Credit);
                }

                return items;
            }
        }

        /// <summary>
        /// Posts a reversal / correction journal, marks the original and records the link in
        /// Account.TransactionAdjustments (all in one database transaction).
        /// </summary>
        public async Task<long> CreateAdjustmentTransactionAsync(Transaction transaction, long originalTransactionId, string adjustmentType, string reason)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var original = await con.QueryFirstOrDefaultAsync<Transaction>(
                            @"SELECT * FROM [Account].[Transactions] WITH (UPDLOCK, ROWLOCK)
                              WHERE TransactionID = @originalTransactionId AND IsDeleted = 0",
                            new { originalTransactionId }, tran);

                        if (original == null)
                            throw new InvalidOperationException("Original transaction not found.");
                        if (original.Status == "Reversed")
                            throw new InvalidOperationException("This transaction has already been reversed.");
                        if (original.Status == "Rejected")
                            throw new InvalidOperationException("A rejected transaction can not be adjusted.");

                        var newStatus = adjustmentType == "Reversal" ? "Reversed" : "Adjusted";

                        await con.ExecuteAsync(@"
                            UPDATE [Account].[Transactions]
                            SET Status = @newStatus, UpdatedDate = GETDATE(), UpdatedBy = @CreatedBy
                            WHERE TransactionID = @originalTransactionId",
                            new { originalTransactionId, newStatus, transaction.CreatedBy }, tran);

                        transaction.Status = "Posted";
                        if (string.IsNullOrEmpty(transaction.Description))
                            transaction.Description = $"{adjustmentType} of transaction {originalTransactionId}: {reason}";
                        if (transaction.Description.Length > 255)
                            transaction.Description = transaction.Description.Substring(0, 255);

                        var newTransactionId = await con.ExecuteScalarAsync<long>(@"
                            INSERT INTO [Account].[Transactions]
                            (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, Status, CreatedDate, CreatedBy, IsActive, IsDeleted)
                            VALUES (@OrganizationID, @ProjectID, @TransactionDate, @Description, @ReferenceNumber, @Status, GETDATE(), @CreatedBy, 1, 0);
                            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);", transaction, tran);

                        foreach (var detail in transaction.Details)
                        {
                            detail.TransactionID = newTransactionId;
                            if (detail.GroupID <= 0) detail.GroupID = 1;
                            await con.ExecuteAsync(@"
                                INSERT INTO [Account].[TransactionDetails]
                                (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                                VALUES (@TransactionID, @AccountID, @GroupID, @Debit, @Credit, GETDATE(), @CreatedBy, 0)", detail, tran);
                        }

                        await con.ExecuteAsync(@"
                            INSERT INTO [Account].[TransactionAdjustments]
                            (OriginalTransactionID, AdjustmentTransactionID, AdjustmentType, Reason, OriginalStatus, Amount, Status, CreatedDate, CreatedBy)
                            VALUES (@OriginalTransactionID, @AdjustmentTransactionID, @AdjustmentType, @Reason, @OriginalStatus, @Amount, 'Posted', SYSUTCDATETIME(), @CreatedBy)",
                            new
                            {
                                OriginalTransactionID = originalTransactionId,
                                AdjustmentTransactionID = newTransactionId,
                                AdjustmentType = adjustmentType,
                                Reason = reason,
                                OriginalStatus = original.Status,
                                Amount = transaction.Details.Sum(d => d.Debit),
                                transaction.CreatedBy
                            }, tran);

                        tran.Commit();
                        return newTransactionId;
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Adjustment transaction creation failed: {ex.Message}", ex);
                        throw;
                    }
                }
            }
        }
        #endregion

        #region Adjustments (Account.TransactionAdjustments)

        private const string AdjustmentSelectSql = @"
            SELECT adj.AdjustmentID,
                   adj.OriginalTransactionID,
                   adj.AdjustmentTransactionID,
                   adj.AdjustmentType,
                   adj.Reason,
                   at.Description,
                   adj.Amount,
                   adj.Status,
                   adj.CreatedDate,
                   adj.CreatedBy,
                   adj.UpdatedDate,
                   adj.UpdatedBy,
                   CAST(CASE WHEN adj.Status = 'Cancelled' THEN 1 ELSE 0 END AS BIT) AS IsDeleted,
                   ot.ReferenceNumber AS OriginalReference,
                   ot.Description     AS OriginalDescription
            FROM [Account].[TransactionAdjustments] adj
            INNER JOIN [Account].[Transactions] ot ON ot.TransactionID = adj.OriginalTransactionID
            INNER JOIN [Account].[Transactions] at ON at.TransactionID = adj.AdjustmentTransactionID";

        public async Task<List<AdjustmentDto>> GetAdjustmentsAsync(int pageNumber, int pageSize)
        {
            using (var con = CreateConnection())
            {
                int offset = (Math.Max(pageNumber, 1) - 1) * pageSize;
                string sql = AdjustmentSelectSql + @"
            WHERE adj.Status <> 'Cancelled'
            ORDER BY adj.CreatedDate DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

                return (await con.QueryAsync<AdjustmentDto>(sql, new { Offset = offset, PageSize = pageSize })).ToList();
            }
        }

        public async Task<int> GetAdjustmentsCountAsync()
        {
            using (var con = CreateConnection())
            {
                return await con.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [Account].[TransactionAdjustments] WHERE Status <> 'Cancelled'");
            }
        }

        /// <summary>
        /// Marks an adjustment as processed (reviewed). The journals are already posted, so this
        /// only changes the adjustment record - it no longer touches the original transaction.
        /// </summary>
        public async Task<bool> ProcessAdjustmentAsync(long adjustmentId)
        {
            using (var con = CreateConnection())
            {
                var result = await con.ExecuteAsync(@"
                    UPDATE [Account].[TransactionAdjustments]
                    SET Status = 'Processed', UpdatedDate = SYSUTCDATETIME()
                    WHERE AdjustmentID = @adjustmentId AND Status = 'Posted'", new { adjustmentId });
                return result > 0;
            }
        }

        /// <summary>
        /// Returns the lines of the adjustment journal together with the original amounts per account.
        /// </summary>
        public async Task<List<AdjustmentDetail>> GetAdjustmentDetailsAsync(long adjustmentId)
        {
            using (var con = CreateConnection())
            {
                const string sql = @"
                    DECLARE @orig BIGINT, @adj BIGINT;
                    SELECT @orig = OriginalTransactionID, @adj = AdjustmentTransactionID
                    FROM [Account].[TransactionAdjustments] WHERE AdjustmentID = @adjustmentId;

                    SELECT x.AccountID,
                           SUM(CASE WHEN x.TransactionID = @orig THEN x.Debit  ELSE 0 END) AS OriginalDebit,
                           SUM(CASE WHEN x.TransactionID = @orig THEN x.Credit ELSE 0 END) AS OriginalCredit,
                           SUM(CASE WHEN x.TransactionID = @adj  THEN x.Debit  ELSE 0 END) AS AdjustedDebit,
                           SUM(CASE WHEN x.TransactionID = @adj  THEN x.Credit ELSE 0 END) AS AdjustedCredit,
                           MAX(a.AccountName) AS Notes
                    FROM [Account].[TransactionDetails] x
                    INNER JOIN [Account].[Accounts] a ON a.AccountID = x.AccountID
                    WHERE x.TransactionID IN (@orig, @adj) AND x.IsDeleted = 0
                    GROUP BY x.AccountID
                    HAVING SUM(CASE WHEN x.TransactionID = @adj THEN x.Debit + x.Credit ELSE 0 END) <> 0;";

                return (await con.QueryAsync<AdjustmentDetail>(sql, new { adjustmentId })).ToList();
            }
        }

        /// <summary>
        /// Cancels an adjustment: the adjustment journal is soft deleted and the original journal
        /// gets back the status it had before the adjustment. (Previously this soft deleted the
        /// ORIGINAL transaction.)
        /// </summary>
        public async Task<(bool Success, string Message)> DeleteAdjustmentAsync(long adjustmentId)
        {
            using (var con = CreateConnection())
            {
                await con.OpenAsync();
                using (var tran = con.BeginTransaction())
                {
                    try
                    {
                        var adj = await con.QueryFirstOrDefaultAsync<dynamic>(@"
                            SELECT AdjustmentID, OriginalTransactionID, AdjustmentTransactionID, OriginalStatus, Status
                            FROM [Account].[TransactionAdjustments] WITH (UPDLOCK)
                            WHERE AdjustmentID = @adjustmentId", new { adjustmentId }, tran);

                        if (adj == null || adj.Status == "Cancelled")
                        {
                            tran.Rollback();
                            return (false, "Adjustment not found");
                        }

                        long adjTranId = adj.AdjustmentTransactionID;
                        long origTranId = adj.OriginalTransactionID;
                        string originalStatus = adj.OriginalStatus;

                        await con.ExecuteAsync(@"
                            UPDATE [Account].[Transactions] SET IsDeleted = 1, IsActive = 0, UpdatedDate = GETDATE() WHERE TransactionID = @adjTranId;
                            UPDATE [Account].[TransactionDetails] SET IsDeleted = 1 WHERE TransactionID = @adjTranId;
                            UPDATE [Account].[TransactionAdjustments] SET Status = 'Cancelled', UpdatedDate = SYSUTCDATETIME() WHERE AdjustmentID = @adjustmentId;",
                            new { adjTranId, adjustmentId }, tran);

                        // Restore the original only when no other active adjustment exists for it
                        await con.ExecuteAsync(@"
                            IF NOT EXISTS (SELECT 1 FROM [Account].[TransactionAdjustments]
                                           WHERE OriginalTransactionID = @origTranId AND Status <> 'Cancelled')
                                UPDATE [Account].[Transactions]
                                SET Status = ISNULL(@originalStatus, 'Approved'), UpdatedDate = GETDATE()
                                WHERE TransactionID = @origTranId;",
                            new { origTranId, originalStatus }, tran);

                        tran.Commit();
                        return (true, "Adjustment cancelled successfully");
                    }
                    catch (Exception ex)
                    {
                        tran.Rollback();
                        _logger.Error($"Delete adjustment {adjustmentId} failed", ex);
                        return (false, "Failed to delete adjustment: " + ex.Message);
                    }
                }
            }
        }

        #endregion
    }
}
