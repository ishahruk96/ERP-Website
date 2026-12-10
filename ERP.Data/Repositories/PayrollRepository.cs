using Dapper;
using ERP.Common.Models;
using ERP.Common.ViewModels;
using log4net;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public partial class PayrollRepository : IPayrollRepository
    {
        private static readonly ILog _logger = LogManager.GetLogger(typeof(PayrollRepository));
        //private readonly string _connectionString;

        public PayrollRepository()
        {
            //_connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
        }

        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
            //return new SqlConnection(_connectionString);
        }

        #region Salary Components

        public async Task<IEnumerable<SalaryComponent>> GetAllSalaryComponentsAsync()
        {
            const string sql = @"
                SELECT c.*, 
                       h.HeadName as AccountHeadName
                FROM [payroll].[SalaryComponents] c
                LEFT JOIN [Account].[AccountHeads] h ON c.AccountHeadId = h.HeadID
                WHERE c.IsActive = 1
                ORDER BY c.ComponentType, c.Name";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<SalaryComponent>(sql);
            }
        }

        public async Task<SalaryComponent> GetSalaryComponentByIdAsync(int id)
        {
            const string sql = @"
                SELECT c.*, 
                       h.HeadName as AccountHeadName
                FROM [payroll].[SalaryComponents] c
                LEFT JOIN [Account].[AccountHeads] h ON c.AccountHeadId = h.HeadID
                WHERE c.ComponentId = @Id AND c.IsActive = 1";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<SalaryComponent>(sql, new { Id = id });
            }
        }

        public async Task<int> AddSalaryComponentAsync(SalaryComponent entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[SalaryComponents] 
                (Name, ComponentType, IsFixed, IsTaxable, AccountHeadId, IsActive, CreatedDate, CreatedBy)
                VALUES (@Name, @ComponentType, @IsFixed, @IsTaxable, @AccountHeadId, @IsActive, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"SalaryComponent added successfully. ID: {id}, Name: {entity.Name}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding SalaryComponent: {entity.Name}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateSalaryComponentAsync(SalaryComponent entity)
        {
            const string sql = @"
                UPDATE [payroll].[SalaryComponents]
                SET Name = @Name,
                    ComponentType = @ComponentType,
                    IsFixed = @IsFixed,
                    IsTaxable = @IsTaxable,
                    AccountHeadId = @AccountHeadId,
                    IsActive = @IsActive,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE ComponentId = @ComponentId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"SalaryComponent updated successfully. ID: {entity.ComponentId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating SalaryComponent ID: {entity.ComponentId}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteSalaryComponentAsync(int id)
        {
            const string sql = @"
                UPDATE [payroll].[SalaryComponents]
                SET IsActive = 0, UpdatedDate = GETDATE()
                WHERE ComponentId = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"SalaryComponent soft-deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting SalaryComponent ID: {id}", ex);
                throw;
            }
        }

        public async Task<bool> ComponentNameExistsAsync(string name, int? excludeId = null)
        {
            var sql = @"SELECT COUNT(1) FROM [payroll].[SalaryComponents] WHERE Name = @Name AND IsActive = 1";
            if (excludeId.HasValue)
                sql += " AND ComponentId != @ExcludeId";

            using (var connection = CreateConnection())
            {
                var count = await connection.ExecuteScalarAsync<int>(sql, new { Name = name, ExcludeId = excludeId });
                return count > 0;
            }
        }

        public async Task<IEnumerable<SalaryComponent>> GetSalaryComponentsByTypeAsync(string componentType)
        {
            const string sql = @"
                SELECT * FROM [payroll].[SalaryComponents]
                WHERE ComponentType = @ComponentType AND IsActive = 1
                ORDER BY Name";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<SalaryComponent>(sql, new { ComponentType = componentType });
            }
        }

        #endregion

        #region Employee Salary Structure

        public async Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresAsync(int employeeId)
        {
            const string sql = @"
                SELECT s.*, 
                       c.Name as ComponentName,
                       c.ComponentType,
                       c.IsTaxable
                FROM [payroll].[EmployeeSalaryStructures] s
                INNER JOIN [payroll].[SalaryComponents] c ON s.ComponentId = c.ComponentId
                WHERE s.EmployeeId = @EmployeeId AND s.IsActive = 1
                ORDER BY s.EffectiveFrom DESC, c.ComponentType, c.Name";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<EmployeeSalaryStructure>(sql, new { EmployeeId = employeeId });
            }
        }

        public async Task<EmployeeSalaryStructure> GetEmployeeSalaryStructureByIdAsync(int id)
        {
            const string sql = @"
                SELECT s.*, 
                       c.Name as ComponentName,
                       c.ComponentType,
                       c.IsTaxable
                FROM [payroll].[EmployeeSalaryStructures] s
                INNER JOIN [payroll].[SalaryComponents] c ON s.ComponentId = c.ComponentId
                WHERE s.Id = @Id AND s.IsActive = 1";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<EmployeeSalaryStructure>(sql, new { Id = id });
            }
        }

        public async Task<IEnumerable<EmployeeSalaryStructure>> GetEmployeeSalaryStructuresByEmployeeAndDateAsync(int employeeId, DateTime date)
        {
            const string sql = @"
                SELECT s.*, 
                       c.Name as ComponentName,
                       c.ComponentType,
                       c.IsTaxable
                FROM [payroll].[EmployeeSalaryStructures] s
                INNER JOIN [payroll].[SalaryComponents] c ON s.ComponentId = c.ComponentId
                WHERE s.EmployeeId = @EmployeeId 
                  AND s.IsActive = 1
                  AND s.EffectiveFrom <= @Date
                  AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @Date)
                ORDER BY c.ComponentType, c.Name";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<EmployeeSalaryStructure>(sql, new { EmployeeId = employeeId, Date = date });
            }
        }

        public async Task<int> AddEmployeeSalaryStructureAsync(EmployeeSalaryStructure entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[EmployeeSalaryStructures] 
                (EmployeeId, ComponentId, Amount, EffectiveFrom, EffectiveTo, IsActive, CreatedDate, CreatedBy)
                VALUES (@EmployeeId, @ComponentId, @Amount, @EffectiveFrom, @EffectiveTo, @IsActive, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"EmployeeSalaryStructure added. ID: {id}, EmployeeId: {entity.EmployeeId}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding EmployeeSalaryStructure for EmployeeId: {entity.EmployeeId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateEmployeeSalaryStructureAsync(EmployeeSalaryStructure entity)
        {
            const string sql = @"
                UPDATE [payroll].[EmployeeSalaryStructures]
                SET Amount = @Amount,
                    EffectiveFrom = @EffectiveFrom,
                    EffectiveTo = @EffectiveTo,
                    IsActive = @IsActive,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE Id = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"EmployeeSalaryStructure updated. ID: {entity.Id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating EmployeeSalaryStructure ID: {entity.Id}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteEmployeeSalaryStructureAsync(int id)
        {
            const string sql = @"
                UPDATE [payroll].[EmployeeSalaryStructures]
                SET IsActive = 0, UpdatedDate = GETDATE()
                WHERE Id = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"EmployeeSalaryStructure soft-deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting EmployeeSalaryStructure ID: {id}", ex);
                throw;
            }
        }

        public async Task<bool> DeactivateOldStructuresAsync(int employeeId, DateTime effectiveFrom)
        {
            const string sql = @"
                UPDATE [payroll].[EmployeeSalaryStructures]
                SET EffectiveTo = DATEADD(day, -1, @EffectiveFrom),
                    UpdatedDate = GETDATE()
                WHERE EmployeeId = @EmployeeId 
                  AND IsActive = 1
                  AND EffectiveFrom < @EffectiveFrom
                  AND EffectiveTo IS NULL;
                -- A revision with the same effective date replaces the earlier rows (previously both stayed
                -- active and generation summed them, which doubled the gross salary).
                UPDATE [payroll].[EmployeeSalaryStructures]
                SET IsActive = 0, UpdatedDate = GETDATE()
                WHERE EmployeeId = @EmployeeId AND IsActive = 1 AND EffectiveFrom >= @EffectiveFrom";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { EmployeeId = employeeId, EffectiveFrom = effectiveFrom });
                    _logger.Info($"Deactivated old structures for EmployeeId: {employeeId}, Count: {rows}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deactivating old structures for EmployeeId: {employeeId}", ex);
                throw;
            }
        }

        #endregion

        #region Payroll Periods

        public async Task<IEnumerable<PayrollPeriod>> GetAllPayrollPeriodsAsync()
        {
            const string sql = @"
                SELECT * FROM [payroll].[PayrollPeriods]
                ORDER BY StartDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<PayrollPeriod>(sql);
            }
        }

        public async Task<PayrollPeriod> GetPayrollPeriodByIdAsync(int id)
        {
            const string sql = @"
                SELECT * FROM [payroll].[PayrollPeriods]
                WHERE PeriodId = @Id";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<PayrollPeriod>(sql, new { Id = id });
            }
        }

        public async Task<PayrollPeriod> GetPayrollPeriodByDateAsync(DateTime date)
        {
            const string sql = @"
                SELECT * FROM [payroll].[PayrollPeriods]
                WHERE @Date BETWEEN StartDate AND EndDate";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<PayrollPeriod>(sql, new { Date = date });
            }
        }

        public async Task<int> AddPayrollPeriodAsync(PayrollPeriod entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[PayrollPeriods] 
                (Name, StartDate, EndDate, Status, IsLocked, CreatedBy, CreatedOn)
                VALUES (@Name, @StartDate, @EndDate, @Status, @IsLocked, @CreatedBy, @CreatedOn);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedOn = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"PayrollPeriod added. ID: {id}, Name: {entity.Name}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding PayrollPeriod: {entity.Name}", ex);
                throw;
            }
        }

        public async Task<bool> UpdatePayrollPeriodAsync(PayrollPeriod entity)
        {
            const string sql = @"
                UPDATE [payroll].[PayrollPeriods]
                SET Name = @Name,
                    StartDate = @StartDate,
                    EndDate = @EndDate,
                    Status = @Status,
                    IsLocked = @IsLocked,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE PeriodId = @PeriodId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"PayrollPeriod updated. ID: {entity.PeriodId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating PayrollPeriod ID: {entity.PeriodId}", ex);
                throw;
            }
        }

        public async Task<bool> DeletePayrollPeriodAsync(int id)
        {
            const string sql = @"
                DELETE FROM [payroll].[PayrollPeriods]
                WHERE PeriodId = @Id AND Status = 'Draft'";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"PayrollPeriod deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting PayrollPeriod ID: {id}", ex);
                throw;
            }
        }

        public async Task<bool> IsPeriodOverlappingAsync(DateTime startDate, DateTime endDate, int? excludeId = null)
        {
            var sql = @"
                SELECT COUNT(1) FROM [payroll].[PayrollPeriods]
                WHERE (@StartDate <= EndDate AND @EndDate >= StartDate)";

            if (excludeId.HasValue)
                sql += " AND PeriodId != @ExcludeId";

            using (var connection = CreateConnection())
            {
                var count = await connection.ExecuteScalarAsync<int>(sql, new
                {
                    StartDate = startDate,
                    EndDate = endDate,
                    ExcludeId = excludeId
                });
                return count > 0;
            }
        }

        #endregion

        #region Payrolls

        public async Task<IEnumerable<Payroll>> GetPayrollsByPeriodIdAsync(int periodId)
        {
            const string sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       emp.EmployeeCode,
                       dept.DepartmentName
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                LEFT JOIN [hr].[Departments] dept ON emp.DepartmentID = dept.DepartmentID
                WHERE p.PeriodId = @PeriodId
                ORDER BY emp.FirstName, emp.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Payroll>(sql, new { PeriodId = periodId });
            }
        }

        public async Task<Payroll> GetPayrollByEmployeeAndPeriodAsync(int employeeId, int periodId)
        {
            const string sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       emp.EmployeeCode
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                WHERE p.EmployeeId = @EmployeeId AND p.PeriodId = @PeriodId";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<Payroll>(sql, new { EmployeeId = employeeId, PeriodId = periodId });
            }
        }

        public async Task<Payroll> GetPayrollByIdAsync(int id)
        {
            const string sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       emp.EmployeeCode,
                       dept.DepartmentName,
                       desig.DesignationName
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                LEFT JOIN [hr].[Departments] dept ON emp.DepartmentID = dept.DepartmentID
                LEFT JOIN [hr].[Designations] desig ON emp.DesignationID = desig.DesignationID
                WHERE p.PayrollId = @Id";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<Payroll>(sql, new { Id = id });
            }
        }

        public async Task<int> AddPayrollAsync(Payroll entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[Payrolls] 
                (PeriodId, EmployeeId, GrossSalary, TotalDeduction, NetSalary, Status, 
                 CreatedDate, CreatedBy, GeneratedOn)
                VALUES (@PeriodId, @EmployeeId, @GrossSalary, @TotalDeduction, @NetSalary, @Status, 
                        @CreatedDate, @CreatedBy, @GeneratedOn);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"Payroll added. ID: {id}, EmployeeId: {entity.EmployeeId}, PeriodId: {entity.PeriodId}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding Payroll for EmployeeId: {entity.EmployeeId}, PeriodId: {entity.PeriodId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdatePayrollAsync(Payroll entity)
        {
            const string sql = @"
                UPDATE [payroll].[Payrolls]
                SET GrossSalary = @GrossSalary,
                    TotalDeduction = @TotalDeduction,
                    NetSalary = @NetSalary,
                    Status = @Status,
                    GeneratedOn = @GeneratedOn,
                    ApprovedBy = @ApprovedBy,
                    ApprovedOn = @ApprovedOn,
                    ReviewedBy = @ReviewedBy,
                    ReviewedOn = @ReviewedOn,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE PayrollId = @PayrollId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"Payroll updated. ID: {entity.PayrollId}, Status: {entity.Status}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating Payroll ID: {entity.PayrollId}", ex);
                throw;
            }
        }

        public async Task<bool> DeletePayrollAsync(int id)
        {
            // Only payrolls that are not yet approved / posted can be deleted (regenerated).
            // Previously the details were always deleted but the header only when Status = 'Draft';
            // generated payrolls ('Generated') therefore lost their lines and stayed as empty duplicates.
            const string deletableFilter = "Status IN ('Draft', 'PendingReview', 'PendingApproval', 'Rejected', 'Generated', 'Reviewed') AND TransactionId IS NULL";

            const string deleteChildren = @"
                DELETE FROM [payroll].[PayrollDetails]
                WHERE PayrollId = @Id AND EXISTS (SELECT 1 FROM [payroll].[Payrolls] WHERE PayrollId = @Id AND " + deletableFilter + @");
                DELETE FROM [payroll].[PayrollAuditTrail]
                WHERE PayrollId = @Id AND EXISTS (SELECT 1 FROM [payroll].[Payrolls] WHERE PayrollId = @Id AND " + deletableFilter + @");";

            const string deletePayroll = @"
                DELETE FROM [payroll].[Payrolls] WHERE PayrollId = @Id AND " + deletableFilter + @"
                  AND NOT EXISTS (SELECT 1 FROM [payroll].[SalaryPayments] WHERE PayrollId = @Id)";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    using (var transaction = connection.BeginTransaction())
                    {
                        await connection.ExecuteAsync(deleteChildren, new { Id = id }, transaction);
                        var rows = await connection.ExecuteAsync(deletePayroll, new { Id = id }, transaction);
                        transaction.Commit();
                        _logger.Info($"Payroll deleted. ID: {id}");
                        return rows > 0;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting Payroll ID: {id}", ex);
                throw;
            }
        }

        public async Task<IEnumerable<Payroll>> GetPayrollsByStatusAsync(string status)
        {
            const string sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                WHERE p.Status = @Status
                ORDER BY p.CreatedDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Payroll>(sql, new { Status = status });
            }
        }

        public async Task<IEnumerable<Payroll>> GetPayrollsByDateRangeAsync(DateTime fromDate, DateTime toDate)
        {
            const string sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       per.Name as PeriodName
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                INNER JOIN [payroll].[PayrollPeriods] per ON p.PeriodId = per.PeriodId
                WHERE p.CreatedDate BETWEEN @FromDate AND @ToDate
                ORDER BY p.CreatedDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Payroll>(sql, new { FromDate = fromDate, ToDate = toDate });
            }
        }

        public async Task<PayrollSummaryViewModel> GetPayrollSummaryByPeriodAsync(int periodId)
        {
            const string sql = @"
                SELECT 
                    @PeriodId as PeriodId,
                    (SELECT Name FROM [payroll].[PayrollPeriods] WHERE PeriodId = @PeriodId) as PeriodName,
                    ISNULL(SUM(CASE WHEN Status <> 'Rejected' THEN 1 ELSE 0 END), 0) as TotalEmployees,
                    ISNULL(SUM(CASE WHEN Status <> 'Rejected' THEN GrossSalary ELSE 0 END), 0) as TotalGrossSalary,
                    ISNULL(SUM(CASE WHEN Status <> 'Rejected' THEN TotalDeduction ELSE 0 END), 0) as TotalDeduction,
                    ISNULL(SUM(CASE WHEN Status <> 'Rejected' THEN NetSalary ELSE 0 END), 0) as TotalNetSalary,
                    ISNULL(SUM(CASE WHEN Status = 'Draft' THEN 1 ELSE 0 END), 0) as DraftCount,
                    ISNULL(SUM(CASE WHEN Status = 'PendingReview' THEN 1 ELSE 0 END), 0) as PendingReviewCount,
                    ISNULL(SUM(CASE WHEN Status = 'PendingApproval' THEN 1 ELSE 0 END), 0) as PendingApprovalCount,
                    ISNULL(SUM(CASE WHEN Status = 'Approved' THEN 1 ELSE 0 END), 0) as ApprovedCount,
                    ISNULL(SUM(CASE WHEN Status = 'PartiallyPaid' THEN 1 ELSE 0 END), 0) as PartiallyPaidCount,
                    ISNULL(SUM(CASE WHEN Status = 'Paid' THEN 1 ELSE 0 END), 0) as PaidCount,
                    ISNULL(SUM(CASE WHEN Status = 'Rejected' THEN 1 ELSE 0 END), 0) as RejectedCount,
                    ISNULL(SUM(PaidAmount), 0) as TotalPaidAmount,
                    ISNULL(SUM(CASE WHEN Status IN ('Approved', 'PartiallyPaid') THEN NetSalary - PaidAmount ELSE 0 END), 0) as TotalRemainingAmount,
                    ISNULL(SUM(CASE WHEN Status = 'Generated' THEN 1 ELSE 0 END), 0) as GeneratedCount,
                    ISNULL(SUM(CASE WHEN Status = 'Reviewed' THEN 1 ELSE 0 END), 0) as ReviewedCount
                FROM [payroll].[Payrolls]
                WHERE PeriodId = @PeriodId";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<PayrollSummaryViewModel>(sql, new { PeriodId = periodId });
            }
        }

        #endregion

        #region Payroll Details

        public async Task<IEnumerable<PayrollDetail>> GetPayrollDetailsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                SELECT d.*, 
                       c.Name as ComponentName,
                       c.ComponentType,
                       c.IsTaxable
                FROM [payroll].[PayrollDetails] d
                INNER JOIN [payroll].[SalaryComponents] c ON d.ComponentId = c.ComponentId
                WHERE d.PayrollId = @PayrollId
                ORDER BY d.ComponentType, c.Name";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<PayrollDetail>(sql, new { PayrollId = payrollId });
            }
        }

        public async Task<int> AddPayrollDetailAsync(PayrollDetail entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[PayrollDetails] 
                (PayrollId, ComponentId, ComponentType, Amount, IsManual, Reference, CreatedDate, CreatedBy)
                VALUES (@PayrollId, @ComponentId, @ComponentType, @Amount, @IsManual, @Reference, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding PayrollDetail for PayrollId: {entity.PayrollId}", ex);
                throw;
            }
        }

        public async Task<bool> AddPayrollDetailsBulkAsync(IEnumerable<PayrollDetail> details)
        {
            const string sql = @"
                INSERT INTO [payroll].[PayrollDetails] 
                (PayrollId, ComponentId, ComponentType, Amount, IsManual, Reference, CreatedDate, CreatedBy)
                VALUES (@PayrollId, @ComponentId, @ComponentType, @Amount, @IsManual, @Reference, @CreatedDate, @CreatedBy)";

            try
            {
                using (var connection = CreateConnection())
                {
                    foreach (var detail in details)
                    {
                        detail.CreatedDate = DateTime.Now;
                    }
                    var rows = await connection.ExecuteAsync(sql, details);
                    _logger.Info($"Added {rows} PayrollDetails for PayrollId: {details.First().PayrollId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error("Error adding PayrollDetails bulk", ex);
                throw;
            }
        }

        public async Task<bool> DeletePayrollDetailsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                DELETE FROM [payroll].[PayrollDetails]
                WHERE PayrollId = @PayrollId";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { PayrollId = payrollId });
                    _logger.Info($"Deleted {rows} PayrollDetails for PayrollId: {payrollId}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting PayrollDetails for PayrollId: {payrollId}", ex);
                throw;
            }
        }

        public async Task<decimal> GetTotalEarningsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                SELECT ISNULL(SUM(Amount), 0) 
                FROM [payroll].[PayrollDetails]
                WHERE PayrollId = @PayrollId AND ComponentType = 'Earning'";

            using (var connection = CreateConnection())
            {
                return await connection.ExecuteScalarAsync<decimal>(sql, new { PayrollId = payrollId });
            }
        }

        public async Task<decimal> GetTotalDeductionsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                SELECT ISNULL(SUM(Amount), 0) 
                FROM [payroll].[PayrollDetails]
                WHERE PayrollId = @PayrollId AND ComponentType = 'Deduction'";

            using (var connection = CreateConnection())
            {
                return await connection.ExecuteScalarAsync<decimal>(sql, new { PayrollId = payrollId });
            }
        }

        #endregion

        #region Employee Loans

        public async Task<IEnumerable<EmployeeLoan>> GetEmployeeLoansByEmployeeIdAsync(int employeeId)
        {
            const string sql = @"
                SELECT * FROM [payroll].[EmployeeLoans]
                WHERE EmployeeId = @EmployeeId
                ORDER BY CreatedDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<EmployeeLoan>(sql, new { EmployeeId = employeeId });
            }
        }

        public async Task<EmployeeLoan> GetEmployeeLoanByIdAsync(int id)
        {
            const string sql = @"
                SELECT l.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[EmployeeLoans] l
                INNER JOIN [hr].[Employees] emp ON l.EmployeeId = emp.EmployeeID
                WHERE l.LoanId = @Id";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<EmployeeLoan>(sql, new { Id = id });
            }
        }

        public async Task<IEnumerable<EmployeeLoan>> GetActiveEmployeeLoansAsync(int employeeId)
        {
            const string sql = @"
                SELECT * FROM [payroll].[EmployeeLoans]
                WHERE EmployeeId = @EmployeeId AND Status = 'Active'
                ORDER BY StartDate";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<EmployeeLoan>(sql, new { EmployeeId = employeeId });
            }
        }

        public async Task<int> AddEmployeeLoanAsync(EmployeeLoan entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[EmployeeLoans] 
                (EmployeeId, Type, PrincipalAmount, MonthlyInstallment, RemainingBalance, 
                 StartDate, EndDate, InterestRate, Status, ApprovedBy, ApprovedOn, CreatedDate, CreatedBy)
                VALUES (@EmployeeId, @Type, @PrincipalAmount, @MonthlyInstallment, @RemainingBalance, 
                        @StartDate, @EndDate, @InterestRate, @Status, @ApprovedBy, @ApprovedOn, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    entity.RemainingBalance = entity.PrincipalAmount;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"EmployeeLoan added. ID: {id}, EmployeeId: {entity.EmployeeId}, Type: {entity.Type}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding EmployeeLoan for EmployeeId: {entity.EmployeeId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateEmployeeLoanAsync(EmployeeLoan entity)
        {
            const string sql = @"
                UPDATE [payroll].[EmployeeLoans]
                SET PrincipalAmount = @PrincipalAmount,
                    MonthlyInstallment = @MonthlyInstallment,
                    RemainingBalance = @RemainingBalance,
                    StartDate = @StartDate,
                    EndDate = @EndDate,
                    InterestRate = @InterestRate,
                    Status = @Status,
                    ApprovedBy = @ApprovedBy,
                    ApprovedOn = @ApprovedOn,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE LoanId = @LoanId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"EmployeeLoan updated. ID: {entity.LoanId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating EmployeeLoan ID: {entity.LoanId}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteEmployeeLoanAsync(int id)
        {
            const string sql = @"
                DELETE FROM [payroll].[EmployeeLoans]
                WHERE LoanId = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"EmployeeLoan deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting EmployeeLoan ID: {id}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateLoanRemainingBalanceAsync(int loanId, decimal amount)
        {
            const string sql = @"
                UPDATE [payroll].[EmployeeLoans]
                SET RemainingBalance = RemainingBalance - @Amount,
                    UpdatedDate = GETDATE()
                WHERE LoanId = @LoanId AND Status = 'Active'";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { LoanId = loanId, Amount = amount });

                    // Check if balance is zero or less, close the loan
                    const string closeSql = @"
                        UPDATE [payroll].[EmployeeLoans]
                        SET Status = 'Closed', UpdatedDate = GETDATE()
                        WHERE LoanId = @LoanId AND RemainingBalance <= 0 AND Status = 'Active'";

                    await connection.ExecuteAsync(closeSql, new { LoanId = loanId });

                    _logger.Info($"Loan balance updated. LoanId: {loanId}, Amount: {amount}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating loan balance. LoanId: {loanId}", ex);
                throw;
            }
        }

        #endregion

        #region Salary Payments

        public async Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                SELECT p.*, 
                       pay.PeriodId,
                       pay.EmployeeId,
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[SalaryPayments] p
                INNER JOIN [payroll].[Payrolls] pay ON p.PayrollId = pay.PayrollId
                INNER JOIN [hr].[Employees] emp ON pay.EmployeeId = emp.EmployeeID
                WHERE p.PayrollId = @PayrollId
                ORDER BY p.PaymentDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<SalaryPayment>(sql, new { PayrollId = payrollId });
            }
        }

        public async Task<SalaryPayment> GetSalaryPaymentByIdAsync(int id)
        {
            const string sql = @"
                SELECT p.*, 
                       pay.PeriodId,
                       pay.EmployeeId,
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[SalaryPayments] p
                INNER JOIN [payroll].[Payrolls] pay ON p.PayrollId = pay.PayrollId
                INNER JOIN [hr].[Employees] emp ON pay.EmployeeId = emp.EmployeeID
                WHERE p.PaymentId = @Id";

            using (var connection = CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<SalaryPayment>(sql, new { Id = id });
            }
        }

        public async Task<int> AddSalaryPaymentAsync(SalaryPayment entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[SalaryPayments] 
                (PayrollId, PaymentMethod, PaymentDate, PaymentReference, Amount, Status, 
                 TransactionId, ApprovedBy, ApprovedOn, CreatedDate, CreatedBy)
                VALUES (@PayrollId, @PaymentMethod, @PaymentDate, @PaymentReference, @Amount, @Status, 
                        @TransactionId, @ApprovedBy, @ApprovedOn, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"SalaryPayment added. ID: {id}, PayrollId: {entity.PayrollId}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding SalaryPayment for PayrollId: {entity.PayrollId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateSalaryPaymentAsync(SalaryPayment entity)
        {
            const string sql = @"
                UPDATE [payroll].[SalaryPayments]
                SET PaymentMethod = @PaymentMethod,
                    PaymentDate = @PaymentDate,
                    PaymentReference = @PaymentReference,
                    Amount = @Amount,
                    Status = @Status,
                    TransactionId = @TransactionId,
                    ApprovedBy = @ApprovedBy,
                    ApprovedOn = @ApprovedOn,
                    UpdatedDate = @UpdatedDate,
                    UpdatedBy = @UpdatedBy
                WHERE PaymentId = @PaymentId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.UpdatedDate = DateTime.Now;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"SalaryPayment updated. ID: {entity.PaymentId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating SalaryPayment ID: {entity.PaymentId}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteSalaryPaymentAsync(int id)
        {
            const string sql = @"
                DELETE FROM [payroll].[SalaryPayments]
                WHERE PaymentId = @Id AND Status = 'Pending'";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"SalaryPayment deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting SalaryPayment ID: {id}", ex);
                throw;
            }
        }

        public async Task<IEnumerable<SalaryPayment>> GetSalaryPaymentsByStatusAsync(string status)
        {
            const string sql = @"
                SELECT p.*, 
                       pay.PeriodId,
                       pay.EmployeeId,
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[SalaryPayments] p
                INNER JOIN [payroll].[Payrolls] pay ON p.PayrollId = pay.PayrollId
                INNER JOIN [hr].[Employees] emp ON pay.EmployeeId = emp.EmployeeID
                WHERE p.Status = @Status
                ORDER BY p.PaymentDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<SalaryPayment>(sql, new { Status = status });
            }
        }

        #endregion

        #region Audit Trail

        public async Task<int> AddAuditTrailAsync(PayrollAuditTrail audit)
        {
            const string sql = @"
                INSERT INTO [payroll].[PayrollAuditTrail] 
                (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks, IPAddress, UserAgent)
                VALUES (@PayrollId, @Action, @FromStatus, @ToStatus, @PerformedBy, @PerformedOn, @Remarks, @IPAddress, @UserAgent);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    audit.PerformedOn = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, audit);
                    _logger.Info($"Audit trail added. PayrollId: {audit.PayrollId}, Action: {audit.Action}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding audit trail for PayrollId: {audit.PayrollId}", ex);
                throw;
            }
        }

        public async Task<IEnumerable<PayrollAuditTrail>> GetAuditTrailsByPayrollIdAsync(int payrollId)
        {
            const string sql = @"
                SELECT * FROM [payroll].[PayrollAuditTrail]
                WHERE PayrollId = @PayrollId
                ORDER BY PerformedOn DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<PayrollAuditTrail>(sql, new { PayrollId = payrollId });
            }
        }

        #endregion

        #region Overtime (Phase 2)

        public async Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByPeriodAsync(int periodId)
        {
            const string sql = @"
                SELECT o.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[OvertimeEntries] o
                INNER JOIN [hr].[Employees] emp ON o.EmployeeId = emp.EmployeeID
                WHERE o.PeriodId = @PeriodId
                ORDER BY o.CreatedDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<OvertimeEntry>(sql, new { PeriodId = periodId });
            }
        }

        public async Task<IEnumerable<OvertimeEntry>> GetOvertimeEntriesByEmployeeAsync(int employeeId)
        {
            const string sql = @"
                SELECT o.*, 
                       p.Name as PeriodName
                FROM [payroll].[OvertimeEntries] o
                INNER JOIN [payroll].[PayrollPeriods] p ON o.PeriodId = p.PeriodId
                WHERE o.EmployeeId = @EmployeeId
                ORDER BY p.StartDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<OvertimeEntry>(sql, new { EmployeeId = employeeId });
            }
        }

        public async Task<int> AddOvertimeEntryAsync(OvertimeEntry entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[OvertimeEntries] 
                (EmployeeId, PeriodId, OvertimeHours, OvertimeRate, Amount, IsApproved, 
                 ApprovedBy, ApprovedOn, CreatedDate, CreatedBy)
                VALUES (@EmployeeId, @PeriodId, @OvertimeHours, @OvertimeRate, @Amount, @IsApproved, 
                        @ApprovedBy, @ApprovedOn, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    entity.Amount = entity.OvertimeHours * entity.OvertimeRate;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"OvertimeEntry added. ID: {id}, EmployeeId: {entity.EmployeeId}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding OvertimeEntry for EmployeeId: {entity.EmployeeId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateOvertimeEntryAsync(OvertimeEntry entity)
        {
            const string sql = @"
                UPDATE [payroll].[OvertimeEntries]
                SET OvertimeHours = @OvertimeHours,
                    OvertimeRate = @OvertimeRate,
                    Amount = @Amount,
                    IsApproved = @IsApproved,
                    ApprovedBy = @ApprovedBy,
                    ApprovedOn = @ApprovedOn
                WHERE OvertimeId = @OvertimeId";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.Amount = entity.OvertimeHours * entity.OvertimeRate;
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"OvertimeEntry updated. ID: {entity.OvertimeId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating OvertimeEntry ID: {entity.OvertimeId}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteOvertimeEntryAsync(int id)
        {
            const string sql = @"
                DELETE FROM [payroll].[OvertimeEntries]
                WHERE OvertimeId = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"OvertimeEntry deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting OvertimeEntry ID: {id}", ex);
                throw;
            }
        }

        #endregion

        #region Bonus (Phase 2)

        public async Task<IEnumerable<BonusEntry>> GetBonusEntriesByPeriodAsync(int periodId)
        {
            const string sql = @"
                SELECT b.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName
                FROM [payroll].[BonusEntries] b
                INNER JOIN [hr].[Employees] emp ON b.EmployeeId = emp.EmployeeID
                WHERE b.PeriodId = @PeriodId
                ORDER BY b.CreatedDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<BonusEntry>(sql, new { PeriodId = periodId });
            }
        }

        public async Task<IEnumerable<BonusEntry>> GetBonusEntriesByEmployeeAsync(int employeeId)
        {
            const string sql = @"
                SELECT b.*, 
                       p.Name as PeriodName
                FROM [payroll].[BonusEntries] b
                INNER JOIN [payroll].[PayrollPeriods] p ON b.PeriodId = p.PeriodId
                WHERE b.EmployeeId = @EmployeeId
                ORDER BY p.StartDate DESC";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<BonusEntry>(sql, new { EmployeeId = employeeId });
            }
        }

        public async Task<int> AddBonusEntryAsync(BonusEntry entity)
        {
            const string sql = @"
                INSERT INTO [payroll].[BonusEntries] 
                (EmployeeId, PeriodId, BonusType, Amount, Description, IsApproved, 
                 ApprovedBy, ApprovedOn, CreatedDate, CreatedBy)
                VALUES (@EmployeeId, @PeriodId, @BonusType, @Amount, @Description, @IsApproved, 
                        @ApprovedBy, @ApprovedOn, @CreatedDate, @CreatedBy);
                SELECT CAST(SCOPE_IDENTITY() as int)";

            try
            {
                using (var connection = CreateConnection())
                {
                    entity.CreatedDate = DateTime.Now;
                    var id = await connection.ExecuteScalarAsync<int>(sql, entity);
                    _logger.Info($"BonusEntry added. ID: {id}, EmployeeId: {entity.EmployeeId}");
                    return id;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding BonusEntry for EmployeeId: {entity.EmployeeId}", ex);
                throw;
            }
        }

        public async Task<bool> UpdateBonusEntryAsync(BonusEntry entity)
        {
            const string sql = @"
                UPDATE [payroll].[BonusEntries]
                SET BonusType = @BonusType,
                    Amount = @Amount,
                    Description = @Description,
                    IsApproved = @IsApproved,
                    ApprovedBy = @ApprovedBy,
                    ApprovedOn = @ApprovedOn
                WHERE BonusId = @BonusId";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, entity);
                    _logger.Info($"BonusEntry updated. ID: {entity.BonusId}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error updating BonusEntry ID: {entity.BonusId}", ex);
                throw;
            }
        }

        public async Task<bool> DeleteBonusEntryAsync(int id)
        {
            const string sql = @"
                DELETE FROM [payroll].[BonusEntries]
                WHERE BonusId = @Id";

            try
            {
                using (var connection = CreateConnection())
                {
                    var rows = await connection.ExecuteAsync(sql, new { Id = id });
                    _logger.Info($"BonusEntry deleted. ID: {id}");
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error deleting BonusEntry ID: {id}", ex);
                throw;
            }
        }

        #endregion

        #region Reports

        public async Task<IEnumerable<Payroll>> GetPayrollsForReportAsync(int periodId, int? departmentId = null)
        {
            var sql = @"
                SELECT p.*, 
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       emp.EmployeeCode,
                       dept.DepartmentName,
                       desig.DesignationName
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                LEFT JOIN [hr].[Departments] dept ON emp.DepartmentID = dept.DepartmentID
                LEFT JOIN [hr].[Designations] desig ON emp.DesignationID = desig.DesignationID
                WHERE p.PeriodId = @PeriodId";

            if (departmentId.HasValue)
                sql += " AND emp.DepartmentID = @DepartmentId";

            sql += " ORDER BY dept.DepartmentName, emp.FirstName, emp.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Payroll>(sql, new { PeriodId = periodId, DepartmentId = departmentId });
            }
        }

        public async Task<Dictionary<string, decimal>> GetDepartmentWiseSalarySummaryAsync(int periodId)
        {
            const string sql = @"
                SELECT 
                    ISNULL(dept.DepartmentName, 'Unassigned') as DepartmentName,
                    ISNULL(SUM(p.NetSalary), 0) as TotalNetSalary
                FROM [payroll].[Payrolls] p
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                LEFT JOIN [hr].[Departments] dept ON emp.DepartmentID = dept.DepartmentID
                WHERE p.PeriodId = @PeriodId
                GROUP BY dept.DepartmentName
                ORDER BY dept.DepartmentName";

            using (var connection = CreateConnection())
            {
                var results = await connection.QueryAsync(sql, new { PeriodId = periodId });
                return results.ToDictionary(
                    r => (string)r.DepartmentName,
                    r => (decimal)r.TotalNetSalary
                );
            }
        }

        public async Task<IEnumerable<PayrollDetail>> GetTaxReportDataAsync(int periodId)
        {
            const string sql = @"
                SELECT d.*, 
                       c.Name as ComponentName,
                       c.IsTaxable,
                       LTRIM(RTRIM(ISNULL(emp.FirstName, '') + ' ' + ISNULL(emp.LastName, ''))) as EmployeeName,
                       emp.EmployeeCode
                FROM [payroll].[PayrollDetails] d
                INNER JOIN [payroll].[Payrolls] p ON d.PayrollId = p.PayrollId
                INNER JOIN [payroll].[SalaryComponents] c ON d.ComponentId = c.ComponentId
                INNER JOIN [hr].[Employees] emp ON p.EmployeeId = emp.EmployeeID
                WHERE p.PeriodId = @PeriodId AND c.IsTaxable = 1
                ORDER BY emp.FirstName, emp.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<PayrollDetail>(sql, new { PeriodId = periodId });
            }
        }

        #endregion


        // Add these methods to PayrollRepository.cs

        public async Task<bool> AddEmployeeSalaryStructuresBulkAsync(List<EmployeeSalaryStructure> structures)
        {
            if (structures == null || !structures.Any())
                return false;

            const string sql = @"
        INSERT INTO [payroll].[EmployeeSalaryStructures] 
        (EmployeeId, ComponentId, Amount, EffectiveFrom, EffectiveTo, IsActive, CreatedDate, CreatedBy)
        VALUES (@EmployeeId, @ComponentId, @Amount, @EffectiveFrom, @EffectiveTo, @IsActive, @CreatedDate, @CreatedBy)";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    using (var transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            foreach (var structure in structures)
                            {
                                structure.CreatedDate = DateTime.Now;
                                await connection.ExecuteAsync(sql, structure, transaction);
                            }
                            transaction.Commit();
                            _logger.Info($"Added {structures.Count} salary structures for EmployeeId: {structures.First().EmployeeId}");
                            return true;
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            _logger.Error($"Error adding salary structures bulk", ex);
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error adding salary structures bulk", ex);
                throw;
            }
        }

        public async Task<bool> ProcessSalaryPaymentTransactionAsync(SalaryPayment payment, Payroll payroll, PayrollAuditTrail audit)
        {
            const string paymentSql = @"
        INSERT INTO [payroll].[SalaryPayments] 
        (PayrollId, PaymentMethod, PaymentDate, PaymentReference, Amount, Status, CreatedDate, CreatedBy)
        VALUES (@PayrollId, @PaymentMethod, @PaymentDate, @PaymentReference, @Amount, @Status, @CreatedDate, @CreatedBy);
        SELECT CAST(SCOPE_IDENTITY() as int)";

            const string payrollSql = @"
        UPDATE [payroll].[Payrolls]
        SET Status = @Status, UpdatedDate = @UpdatedDate
        WHERE PayrollId = @PayrollId";

            const string auditSql = @"
        INSERT INTO [payroll].[PayrollAuditTrail] 
        (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
        VALUES (@PayrollId, @Action, @FromStatus, @ToStatus, @PerformedBy, @PerformedOn, @Remarks)";

            try
            {
                using (var connection = CreateConnection())
                {
                    await connection.OpenAsync();
                    using (var transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            // Insert payment
                            payment.CreatedDate = DateTime.Now;
                            var paymentId = await connection.ExecuteScalarAsync<int>(paymentSql, payment, transaction);

                            // Update payroll
                            payroll.UpdatedDate = DateTime.Now;
                            await connection.ExecuteAsync(payrollSql, payroll, transaction);

                            // Insert audit
                            audit.PerformedOn = DateTime.Now;
                            await connection.ExecuteAsync(auditSql, audit, transaction);

                            transaction.Commit();
                            _logger.Info($"Salary payment transaction completed for payroll {payroll.PayrollId}");
                            return true;
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            _logger.Error($"Error processing salary payment transaction", ex);
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Error processing salary payment transaction", ex);
                throw;
            }
        }

        #region Accounting integration / payroll workflow (atomic)

        /// <summary>
        /// Approved unpaid leave days of an employee that fall inside a date range (holidays excluded).
        /// </summary>
        public async Task<decimal> GetUnpaidLeaveDaysAsync(int employeeId, DateTime startDate, DateTime endDate)
        {
            const string sql = @"
                ;WITH days AS (
                    SELECT TOP (DATEDIFF(DAY, @StartDate, @EndDate) + 1)
                           DATEADD(DAY, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1, @StartDate) AS d
                    FROM sys.all_objects
                )
                SELECT COUNT(DISTINCT days.d)
                FROM days
                INNER JOIN [hr].[LeaveRequests] lr ON days.d BETWEEN lr.StartDate AND lr.EndDate
                INNER JOIN [hr].[LeaveTypes] lt ON lt.LeaveTypeID = lr.LeaveTypeID
                WHERE lr.EmployeeID = @EmployeeId
                  AND lr.Status = 'Approved'
                  AND ISNULL(lt.IsPaid, 1) = 0
                  AND NOT EXISTS (SELECT 1 FROM [hr].[Holidays] h WHERE h.HolidayDate = days.d)";

            using (var connection = CreateConnection())
            {
                return await connection.ExecuteScalarAsync<decimal>(sql, new { EmployeeId = employeeId, StartDate = startDate.Date, EndDate = endDate.Date });
            }
        }

        #endregion
    }
}
