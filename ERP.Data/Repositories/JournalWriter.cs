using Dapper;
using ERP.Common.Models;
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>
    /// Writes an automatic (system) journal into Account.Transactions / TransactionDetails using the
    /// caller's connection and SQL transaction, so the business document (invoice, payroll, receipt ...)
    /// and its journal are committed - or rolled back - together.
    /// </summary>
    public static class JournalWriter
    {
        public const string PostedStatus = "Posted";

        public static async Task<long> InsertAsync(IDbConnection con, IDbTransaction tran, JournalPostingRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            // Merge lines per account & side, drop zero lines
            var lines = request.Lines
                .Where(l => l.Debit != 0 || l.Credit != 0)
                .GroupBy(l => new { l.AccountID, IsDebit = l.Debit > 0 })
                .Select(g => new JournalLine(g.Key.AccountID, Math.Round(g.Sum(x => x.Debit), 2), Math.Round(g.Sum(x => x.Credit), 2)))
                .ToList();

            if (lines.Count < 2)
                throw new InvalidOperationException("Automatic journal needs at least two lines.");
            if (lines.Any(l => l.AccountID <= 0))
                throw new InvalidOperationException("Automatic journal has a line without account. Check Account > Posting Setup.");
            if (lines.Any(l => l.Debit < 0 || l.Credit < 0))
                throw new InvalidOperationException("Automatic journal has a negative amount.");

            var dr = lines.Sum(l => l.Debit);
            var cr = lines.Sum(l => l.Credit);
            if (dr != cr)
                throw new InvalidOperationException($"Automatic journal is not balanced (debit {dr:N2}, credit {cr:N2}).");

            var transactionId = await con.ExecuteScalarAsync<long>(@"
                INSERT INTO [Account].[Transactions]
                (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, Status, CreatedDate, CreatedBy, IsActive, IsDeleted)
                VALUES (@OrganizationID, @ProjectID, @TransactionDate, @Description, @ReferenceNumber, @Status, GETDATE(), @CreatedBy, 1, 0);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                new
                {
                    request.OrganizationID,
                    request.ProjectID,
                    request.TransactionDate,
                    Description = Truncate(request.Description, 255),
                    ReferenceNumber = Truncate(request.ReferenceNumber, 50),
                    Status = PostedStatus,
                    request.CreatedBy
                }, tran);

            foreach (var l in lines)
            {
                await con.ExecuteAsync(@"
                    INSERT INTO [Account].[TransactionDetails]
                    (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
                    VALUES (@TransactionID, @AccountID, 1, @Debit, @Credit, GETDATE(), @CreatedBy, 0)",
                    new { TransactionID = transactionId, l.AccountID, l.Debit, l.Credit, request.CreatedBy }, tran);
            }

            return transactionId;
        }

        /// <summary>
        /// Posts the mirror image of an existing journal (debit/credit swapped), marks the original as
        /// Reversed and records the link in Account.TransactionAdjustments. Used when a posted document is cancelled.
        /// </summary>
        public static async Task<long> ReverseAsync(IDbConnection con, IDbTransaction tran, long originalTransactionId, string reason, Guid? userId, DateTime? reversalDate = null)
        {
            var original = await con.QueryFirstOrDefaultAsync<Transaction>(
                "SELECT * FROM [Account].[Transactions] WITH (UPDLOCK) WHERE TransactionID = @id AND IsDeleted = 0",
                new { id = originalTransactionId }, tran);
            if (original == null)
                throw new InvalidOperationException($"Journal {originalTransactionId} not found.");
            if (original.Status == "Reversed")
                throw new InvalidOperationException($"Journal {original.ReferenceNumber} is already reversed.");

            var lines = (await con.QueryAsync<TransactionDetail>(
                "SELECT * FROM [Account].[TransactionDetails] WHERE TransactionID = @id AND IsDeleted = 0",
                new { id = originalTransactionId }, tran)).ToList();

            var request = new JournalPostingRequest
            {
                OrganizationID = original.OrganizationID,
                ProjectID = original.ProjectID,
                TransactionDate = reversalDate ?? DateTime.Now,
                ReferenceNumber = "REV-" + original.ReferenceNumber,
                Description = $"Reversal of {original.ReferenceNumber}: {reason}",
                CreatedBy = userId,
                Lines = lines.Select(l => new JournalLine(l.AccountID, l.Credit, l.Debit)).ToList()
            };
            var newId = await InsertAsync(con, tran, request);

            await con.ExecuteAsync(@"
                UPDATE [Account].[Transactions] SET Status = 'Reversed', UpdatedDate = GETDATE(), UpdatedBy = @userId WHERE TransactionID = @originalTransactionId;
                INSERT INTO [Account].[TransactionAdjustments]
                    (OriginalTransactionID, AdjustmentTransactionID, AdjustmentType, Reason, OriginalStatus, Amount, Status, CreatedDate, CreatedBy)
                VALUES (@originalTransactionId, @newId, 'Reversal', @reason, @status, @amount, 'Posted', SYSUTCDATETIME(), @userId);",
                new { originalTransactionId, newId, reason = Truncate(reason, 500), status = original.Status, amount = lines.Sum(l => l.Debit), userId }, tran);

            return newId;
        }

        private static string Truncate(string value, int length)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= length ? value : value.Substring(0, length);
        }
    }
}
