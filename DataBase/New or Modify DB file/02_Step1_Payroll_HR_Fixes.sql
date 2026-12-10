/* =====================================================================================
   STEP 1 - SCRIPT 02 : Payroll / HR fixes
   -------------------------------------------------------------------------------------
   Run AFTER script 01, with your ERP database selected.  Idempotent.

     1. payroll.Payrolls.TransactionId       - journal posted when the payroll is approved.
     2. Unique index (PeriodId, EmployeeId)   - one payroll per employee per period.
        Regenerating a period previously left duplicate payroll headers; the script
        removes empty orphan duplicates (headers that have no detail lines and are still
        in Draft/Generated status) before creating the index.
     3. hr.LeaveRequests                      - TotalDays, ApprovedOn, ApproverRemarks,
                                                ApprovedByUser columns + FK on ApprovedBy.
     4. hr.Attendance                         - Remarks, WorkHours columns and a unique
                                                index (EmployeeID, AttendanceDate).
   ===================================================================================== */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- required for filtered indexes (SSMS default)
GO

/* 1. Payroll journal link --------------------------------------------------------------- */
IF COL_LENGTH(N'payroll.Payrolls', N'TransactionId') IS NULL
BEGIN
    ALTER TABLE [payroll].[Payrolls] ADD [TransactionId] BIGINT NULL;
    PRINT 'Added payroll.Payrolls.TransactionId';
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Payrolls_Transactions')
    ALTER TABLE [payroll].[Payrolls] ADD CONSTRAINT [FK_Payrolls_Transactions]
        FOREIGN KEY ([TransactionId]) REFERENCES [Account].[Transactions]([TransactionID]);
GO

/* 2. One payroll per employee / period -------------------------------------------------- */
;WITH d AS (
    SELECT p.PayrollId,
           ROW_NUMBER() OVER (PARTITION BY p.PeriodId, p.EmployeeId
                              ORDER BY CASE WHEN EXISTS (SELECT 1 FROM payroll.PayrollDetails x WHERE x.PayrollId = p.PayrollId) THEN 0 ELSE 1 END,
                                       p.PayrollId DESC) AS rn
    FROM payroll.Payrolls p
)
SELECT PayrollId INTO #orphans
FROM d
WHERE rn > 1
  AND PayrollId IN (SELECT PayrollId FROM payroll.Payrolls WHERE Status IN ('Draft','Generated'))
  AND NOT EXISTS (SELECT 1 FROM payroll.PayrollDetails x WHERE x.PayrollId = d.PayrollId)
  AND NOT EXISTS (SELECT 1 FROM payroll.SalaryPayments s WHERE s.PayrollId = d.PayrollId);

DELETE FROM payroll.PayrollAuditTrail WHERE PayrollId IN (SELECT PayrollId FROM #orphans);
DELETE FROM payroll.Payrolls          WHERE PayrollId IN (SELECT PayrollId FROM #orphans);
PRINT CONCAT('Removed orphan duplicate payroll headers: ', @@ROWCOUNT);
DROP TABLE #orphans;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Payrolls_Period_Employee' AND object_id = OBJECT_ID(N'[payroll].[Payrolls]'))
BEGIN
    IF EXISTS (SELECT PeriodId, EmployeeId FROM payroll.Payrolls GROUP BY PeriodId, EmployeeId HAVING COUNT(*) > 1)
        PRINT 'WARNING: duplicate payrolls (with details) still exist for the same employee/period. Review them manually, then re-run this script to create UX_Payrolls_Period_Employee.';
    ELSE
    BEGIN
        CREATE UNIQUE NONCLUSTERED INDEX [UX_Payrolls_Period_Employee] ON [payroll].[Payrolls]([PeriodId], [EmployeeId]);
        PRINT 'Created UX_Payrolls_Period_Employee';
    END
END
GO

/* 3. Leave requests --------------------------------------------------------------------- */
IF COL_LENGTH(N'hr.LeaveRequests', N'TotalDays') IS NULL
    ALTER TABLE [hr].[LeaveRequests] ADD [TotalDays] DECIMAL(6,1) NULL;
GO
IF COL_LENGTH(N'hr.LeaveRequests', N'ApprovedOn') IS NULL
    ALTER TABLE [hr].[LeaveRequests] ADD [ApprovedOn] DATETIME NULL;
GO
IF COL_LENGTH(N'hr.LeaveRequests', N'ApproverRemarks') IS NULL
    ALTER TABLE [hr].[LeaveRequests] ADD [ApproverRemarks] NVARCHAR(300) NULL;
GO
IF COL_LENGTH(N'hr.LeaveRequests', N'ApprovedByUser') IS NULL
    ALTER TABLE [hr].[LeaveRequests] ADD [ApprovedByUser] UNIQUEIDENTIFIER NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_LeaveRequests_ApprovedBy')
    ALTER TABLE [hr].[LeaveRequests] WITH NOCHECK ADD CONSTRAINT [FK_LeaveRequests_ApprovedBy]
        FOREIGN KEY ([ApprovedBy]) REFERENCES [hr].[Employees]([EmployeeID]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_LeaveRequests_Dates')
    ALTER TABLE [hr].[LeaveRequests] WITH NOCHECK ADD CONSTRAINT [CK_LeaveRequests_Dates] CHECK ([EndDate] >= [StartDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LeaveRequests_Employee' AND object_id = OBJECT_ID(N'[hr].[LeaveRequests]'))
    CREATE NONCLUSTERED INDEX [IX_LeaveRequests_Employee] ON [hr].[LeaveRequests]([EmployeeID], [StartDate]) INCLUDE ([EndDate], [Status], [LeaveTypeID]);
GO

/* 4. Attendance ------------------------------------------------------------------------- */
IF COL_LENGTH(N'hr.Attendance', N'Remarks') IS NULL
    ALTER TABLE [hr].[Attendance] ADD [Remarks] NVARCHAR(250) NULL;
GO
IF COL_LENGTH(N'hr.Attendance', N'WorkHours') IS NULL
    ALTER TABLE [hr].[Attendance] ADD [WorkHours] DECIMAL(5,2) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Attendance_Employee_Date' AND object_id = OBJECT_ID(N'[hr].[Attendance]'))
BEGIN
    IF EXISTS (SELECT EmployeeID, AttendanceDate FROM hr.Attendance GROUP BY EmployeeID, AttendanceDate HAVING COUNT(*) > 1)
        PRINT 'WARNING: duplicate attendance rows exist - clean them up and re-run to create UX_Attendance_Employee_Date.';
    ELSE
        CREATE UNIQUE NONCLUSTERED INDEX [UX_Attendance_Employee_Date] ON [hr].[Attendance]([EmployeeID], [AttendanceDate]);
END
GO

PRINT 'Script 02 completed.';
GO
