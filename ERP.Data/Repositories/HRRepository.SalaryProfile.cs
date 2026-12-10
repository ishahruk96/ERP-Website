using Dapper;
using ERP.Common.Models;
using System;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>Employee salary profile: bank / payment details and leaving information.</summary>
    public partial class HRRepository
    {
        public async Task<EmployeePaymentInfo> GetEmployeePaymentInfoAsync(int employeeId)
        {
            using (var conn = CreateConnection())
                return await conn.QueryFirstOrDefaultAsync<EmployeePaymentInfo>(
                    "SELECT * FROM [hr].[EmployeePaymentInfo] WHERE EmployeeID = @employeeId", new { employeeId });
        }

        public async Task<bool> SaveEmployeePaymentInfoAsync(EmployeePaymentInfo info)
        {
            const string sql = @"
                MERGE [hr].[EmployeePaymentInfo] AS t
                USING (SELECT @EmployeeID AS EmployeeID) AS s ON t.EmployeeID = s.EmployeeID
                WHEN MATCHED THEN UPDATE SET
                    PaymentMethod = @PaymentMethod, BankName = @BankName, BranchName = @BranchName, AccountName = @AccountName,
                    AccountNumber = @AccountNumber, RoutingNumber = @RoutingNumber, MobileWalletProvider = @MobileWalletProvider,
                    MobileWalletNumber = @MobileWalletNumber, TaxIdentificationNo = @TaxIdentificationNo,
                    UpdatedDate = GETDATE(), UpdatedBy = @UpdatedBy
                WHEN NOT MATCHED THEN INSERT
                    (EmployeeID, PaymentMethod, BankName, BranchName, AccountName, AccountNumber, RoutingNumber,
                     MobileWalletProvider, MobileWalletNumber, TaxIdentificationNo, UpdatedDate, UpdatedBy)
                    VALUES (@EmployeeID, @PaymentMethod, @BankName, @BranchName, @AccountName, @AccountNumber, @RoutingNumber,
                     @MobileWalletProvider, @MobileWalletNumber, @TaxIdentificationNo, GETDATE(), @UpdatedBy);";
            using (var conn = CreateConnection())
                return await conn.ExecuteAsync(sql, info) > 0;
        }

        /// <summary>
        /// Records (or clears) an employee's last working day. When <paramref name="deactivate"/> is true the employee
        /// is also set inactive; payroll still includes the employee for the periods up to the termination date.
        /// </summary>
        public async Task<bool> UpdateEmployeeTerminationAsync(int employeeId, DateTime? terminationDate, string reason, bool deactivate)
        {
            using (var conn = CreateConnection())
                return await conn.ExecuteAsync(@"
                    UPDATE [hr].[Employees]
                    SET TerminationDate = @terminationDate, TerminationReason = @reason,
                        IsActive = CASE WHEN @terminationDate IS NULL THEN 1 WHEN @deactivate = 1 THEN 0 ELSE IsActive END
                    WHERE EmployeeID = @employeeId",
                    new { employeeId, terminationDate = terminationDate.HasValue ? terminationDate.Value.Date : (DateTime?)null, reason, deactivate }) > 0;
        }

        /// <summary>Name of the payroll period whose approved (posted) payroll of the employee covers the date, else null.</summary>
        public async Task<string> GetPostedPayrollPeriodForDateAsync(int employeeId, DateTime date)
        {
            using (var conn = CreateConnection())
                return await conn.QueryFirstOrDefaultAsync<string>(@"
                    SELECT TOP 1 pp.Name FROM [payroll].[Payrolls] p
                    INNER JOIN [payroll].[PayrollPeriods] pp ON pp.PeriodId = p.PeriodId
                    WHERE p.EmployeeId = @employeeId AND @date BETWEEN pp.StartDate AND pp.EndDate
                      AND p.Status IN ('Approved', 'PartiallyPaid', 'Paid')", new { employeeId, date = date.Date });
        }

        /// <summary>Number of other employees that use the same employee code (duplicate code check).</summary>
        public async Task<int> CountEmployeeCodeAsync(string employeeCode, int excludeEmployeeId)
        {
            if (string.IsNullOrWhiteSpace(employeeCode)) return 0;
            using (var conn = CreateConnection())
                return await conn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM [hr].[Employees] WHERE LTRIM(RTRIM(EmployeeCode)) = LTRIM(RTRIM(@employeeCode)) AND EmployeeID <> @excludeEmployeeId",
                    new { employeeCode, excludeEmployeeId });
        }
    }
}
