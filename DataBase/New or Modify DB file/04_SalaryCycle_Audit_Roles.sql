/* =====================================================================================
   SCRIPT 04 : Salary payment cycle, audit log, roles, data rules
   -------------------------------------------------------------------------------------
   Run AFTER scripts 01-03 with your ERP database selected. Idempotent (safe to re-run).
   Nothing here deletes business data. Existing payroll statuses are migrated, not lost.

   A. security.AuditLogs           append-only audit trail (UPDATE / DELETE blocked by trigger)
   B. Roles                        HR, PayrollPreparer, PayrollReviewer, PayrollApprover,
                                   Accountant, Auditor (+ SuperAdmin if missing)
   C. Account.AccountMappings      RequiredAccountType per posting key (mapping validation)
   D. payroll.Payrolls             PaidAmount, submit / reject tracking, new workflow statuses
                                     Generated -> Draft, Reviewed -> PendingApproval
   E. payroll.SalaryPayments       paid-from account, cancellation, batch reference
   F. payroll.PayrollPeriods       EndDate >= StartDate rule
   G. payroll.EmployeeLoans        approval / disbursement tracking
   H. payroll.LoanTransactions     loan ledger (disbursement + one installment per payroll)
   I. hr.EmployeePaymentInfo       employee bank / wallet details (kept apart from hr.Employees)
   J. hr.Employees                 TerminationDate / TerminationReason
   K. hr.Attendance                Source + correction tracking
   ===================================================================================== */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ----------------------------------------------------------------- A. Audit log */
IF OBJECT_ID(N'security.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE security.AuditLogs(
        AuditLogID  BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        EventTime   DATETIME2(3)     NOT NULL CONSTRAINT DF_AuditLogs_EventTime DEFAULT (SYSDATETIME()),
        UserId      UNIQUEIDENTIFIER NULL,
        UserName    NVARCHAR(256)    NULL,
        RoleName    NVARCHAR(256)    NULL,
        Module      NVARCHAR(50)     NOT NULL,
        Action      NVARCHAR(100)    NOT NULL,
        EntityName  NVARCHAR(100)    NULL,
        RecordId    NVARCHAR(100)    NULL,
        Description NVARCHAR(1000)   NULL,
        OldValues   NVARCHAR(MAX)    NULL,
        NewValues   NVARCHAR(MAX)    NULL,
        IsSuccess   BIT              NOT NULL CONSTRAINT DF_AuditLogs_IsSuccess DEFAULT (1),
        IPAddress   NVARCHAR(64)     NULL,
        UserAgent   NVARCHAR(512)    NULL
    );
    CREATE INDEX IX_AuditLogs_EventTime ON security.AuditLogs(EventTime DESC);
    CREATE INDEX IX_AuditLogs_Module_Record ON security.AuditLogs(Module, EntityName, RecordId);
    CREATE INDEX IX_AuditLogs_User ON security.AuditLogs(UserId, EventTime DESC);
    PRINT 'Created security.AuditLogs';
END
GO
-- Audit records can only be inserted
CREATE OR ALTER TRIGGER security.TR_AuditLogs_NoChange
ON security.AuditLogs
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    RAISERROR('Audit log records are read-only and can not be changed or deleted.', 16, 1);
    ROLLBACK TRANSACTION;
END
GO

/* ----------------------------------------------------------------- B. Roles */
;WITH r(RoleName) AS (
    SELECT 'SuperAdmin' UNION ALL SELECT 'HR' UNION ALL SELECT 'PayrollPreparer' UNION ALL
    SELECT 'PayrollReviewer' UNION ALL SELECT 'PayrollApprover' UNION ALL SELECT 'Accountant' UNION ALL SELECT 'Auditor'
)
INSERT INTO security.aspnet_Roles(ApplicationId, RoleId, RoleName, LoweredRoleName, Description)
SELECT a.ApplicationId, NEWID(), r.RoleName, LOWER(r.RoleName),
       CASE r.RoleName
            WHEN 'HR' THEN 'Employees, leave, attendance and salary information'
            WHEN 'PayrollPreparer' THEN 'Prepares payroll (periods, generation, overtime, bonus, loans)'
            WHEN 'PayrollReviewer' THEN 'Reviews prepared payroll'
            WHEN 'PayrollApprover' THEN 'Approves payroll and employee loans'
            WHEN 'Accountant' THEN 'Accounting, journals, posting setup and salary payments'
            WHEN 'Auditor' THEN 'Read-only access including audit logs'
            ELSE 'Full access' END
FROM security.aspnet_Applications a
CROSS JOIN r
WHERE NOT EXISTS (SELECT 1 FROM security.aspnet_Roles x WHERE x.ApplicationId = a.ApplicationId AND x.LoweredRoleName = LOWER(r.RoleName));
PRINT CONCAT('Roles added: ', @@ROWCOUNT);
GO

/* ----------------------------------------------------------------- C. Posting mapping rules */
IF COL_LENGTH(N'Account.AccountMappings', N'RequiredAccountType') IS NULL
    ALTER TABLE Account.AccountMappings ADD RequiredAccountType NVARCHAR(50) NULL;
GO
UPDATE Account.AccountMappings SET RequiredAccountType = CASE MappingKey
        WHEN 'PAYROLL_SALARY_EXPENSE'    THEN 'Expense'
        WHEN 'PAYROLL_SALARY_PAYABLE'    THEN 'Liability'
        WHEN 'PAYROLL_DEDUCTION_PAYABLE' THEN 'Liability'
        WHEN 'PAYROLL_EMPLOYEE_LOAN'     THEN 'Asset'
        WHEN 'PAYROLL_PAYMENT_ACCOUNT'   THEN 'Asset'
        WHEN 'SALES_RECEIVABLE'          THEN 'Asset'
        WHEN 'SALES_REVENUE'             THEN 'Revenue'
        WHEN 'SALES_TAX_OUTPUT'          THEN 'Liability'
        WHEN 'SALES_DISCOUNT'            THEN 'Expense|Revenue'
        WHEN 'SALES_RETURNS'             THEN 'Expense|Revenue'
        WHEN 'SALES_FREIGHT'             THEN 'Revenue'
        WHEN 'SALES_DEPOSIT_ACCOUNT'     THEN 'Asset'
        ELSE RequiredAccountType END
WHERE RequiredAccountType IS NULL;
GO

/* ----------------------------------------------------------------- D. Payrolls */
IF COL_LENGTH(N'payroll.Payrolls', N'PaidAmount') IS NULL
    ALTER TABLE payroll.Payrolls ADD PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_Payrolls_PaidAmount DEFAULT (0);
GO
IF COL_LENGTH(N'payroll.Payrolls', N'SubmittedBy') IS NULL
    ALTER TABLE payroll.Payrolls ADD SubmittedBy UNIQUEIDENTIFIER NULL, SubmittedOn DATETIME NULL,
                                     RejectedBy UNIQUEIDENTIFIER NULL, RejectedOn DATETIME NULL, RejectionReason NVARCHAR(500) NULL;
GO
-- New workflow: Draft -> PendingReview -> PendingApproval -> Approved -> PartiallyPaid -> Paid ; Rejected
UPDATE payroll.Payrolls SET Status = 'Draft'           WHERE Status = 'Generated';
UPDATE payroll.Payrolls SET Status = 'PendingApproval' WHERE Status = 'Reviewed';
GO
-- PaidAmount from recorded payments
UPDATE p SET PaidAmount = x.Paid
FROM payroll.Payrolls p
CROSS APPLY (SELECT ISNULL(SUM(s.Amount), 0) AS Paid FROM payroll.SalaryPayments s WHERE s.PayrollId = p.PayrollId AND s.Status = 'Paid') x
WHERE p.PaidAmount <> x.Paid;
UPDATE payroll.Payrolls SET Status = 'PartiallyPaid'
WHERE Status IN ('Approved','Paid') AND PaidAmount > 0 AND PaidAmount < NetSalary;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Payrolls_Status')
    ALTER TABLE payroll.Payrolls WITH NOCHECK ADD CONSTRAINT CK_Payrolls_Status
        CHECK (Status IN ('Draft','PendingReview','PendingApproval','Approved','PartiallyPaid','Paid','Rejected'));
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Payrolls_Amounts')
    ALTER TABLE payroll.Payrolls WITH NOCHECK ADD CONSTRAINT CK_Payrolls_Amounts
        CHECK (GrossSalary >= 0 AND TotalDeduction >= 0 AND PaidAmount >= 0 AND PaidAmount <= NetSalary);
GO

/* ----------------------------------------------------------------- E. Salary payments */
IF COL_LENGTH(N'payroll.SalaryPayments', N'PaymentAccountID') IS NULL
    ALTER TABLE payroll.SalaryPayments ADD PaymentAccountID INT NULL,
                                           BatchReference NVARCHAR(50) NULL,
                                           CancelledBy UNIQUEIDENTIFIER NULL, CancelledOn DATETIME NULL, CancelReason NVARCHAR(300) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_SalaryPayments_PaymentAccount')
    ALTER TABLE payroll.SalaryPayments ADD CONSTRAINT FK_SalaryPayments_PaymentAccount FOREIGN KEY (PaymentAccountID) REFERENCES Account.Accounts(AccountID);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_SalaryPayments_Amount')
    ALTER TABLE payroll.SalaryPayments WITH NOCHECK ADD CONSTRAINT CK_SalaryPayments_Amount CHECK (Amount > 0);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalaryPayments_Date' AND object_id = OBJECT_ID('payroll.SalaryPayments'))
    CREATE INDEX IX_SalaryPayments_Date ON payroll.SalaryPayments(PaymentDate) INCLUDE (PayrollId, Amount, Status);
GO

/* ----------------------------------------------------------------- F. Periods */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_PayrollPeriods_Dates')
    ALTER TABLE payroll.PayrollPeriods WITH NOCHECK ADD CONSTRAINT CK_PayrollPeriods_Dates CHECK (EndDate >= StartDate);
GO

/* ----------------------------------------------------------------- G. Employee loans */
IF COL_LENGTH(N'payroll.EmployeeLoans', N'DisbursementTransactionId') IS NULL
    ALTER TABLE payroll.EmployeeLoans ADD DisbursementTransactionId BIGINT NULL, DisbursedOn DATE NULL,
                                          PaymentAccountID INT NULL, RejectionReason NVARCHAR(300) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_EmployeeLoans_DisbursementTransaction')
    ALTER TABLE payroll.EmployeeLoans ADD CONSTRAINT FK_EmployeeLoans_DisbursementTransaction FOREIGN KEY (DisbursementTransactionId) REFERENCES Account.Transactions(TransactionID);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_EmployeeLoans_PaymentAccount')
    ALTER TABLE payroll.EmployeeLoans ADD CONSTRAINT FK_EmployeeLoans_PaymentAccount FOREIGN KEY (PaymentAccountID) REFERENCES Account.Accounts(AccountID);
GO

/* ----------------------------------------------------------------- H. Loan ledger */
IF OBJECT_ID(N'payroll.LoanTransactions', N'U') IS NULL
BEGIN
    CREATE TABLE payroll.LoanTransactions(
        LoanTransactionID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoanTransactions PRIMARY KEY,
        LoanId                INT NOT NULL CONSTRAINT FK_LoanTransactions_Loan REFERENCES payroll.EmployeeLoans(LoanId),
        PayrollId             INT NULL CONSTRAINT FK_LoanTransactions_Payroll REFERENCES payroll.Payrolls(PayrollId),
        TransactionType       NVARCHAR(20) NOT NULL,        -- Disbursement | Installment | Adjustment
        Amount                DECIMAL(18,2) NOT NULL,
        TransactionDate       DATE NOT NULL,
        BalanceAfter          DECIMAL(18,2) NOT NULL,
        AccountingTransactionId BIGINT NULL CONSTRAINT FK_LoanTransactions_Journal REFERENCES Account.Transactions(TransactionID),
        Remarks               NVARCHAR(300) NULL,
        CreatedDate           DATETIME NOT NULL CONSTRAINT DF_LoanTransactions_Created DEFAULT (GETDATE()),
        CreatedBy             UNIQUEIDENTIFIER NULL,
        CONSTRAINT CK_LoanTransactions_Type CHECK (TransactionType IN ('Disbursement','Installment','Adjustment')),
        CONSTRAINT CK_LoanTransactions_Amount CHECK (Amount > 0)
    );
    -- one installment per loan per payroll: payroll regeneration / re-approval can never deduct twice
    CREATE UNIQUE INDEX UX_LoanTransactions_Installment ON payroll.LoanTransactions(LoanId, PayrollId)
        WHERE TransactionType = 'Installment' AND PayrollId IS NOT NULL;
    CREATE INDEX IX_LoanTransactions_Loan ON payroll.LoanTransactions(LoanId, TransactionDate);
    PRINT 'Created payroll.LoanTransactions';

    -- history for installments already deducted by approved / paid payrolls (balances are not changed)
    INSERT INTO payroll.LoanTransactions(LoanId, PayrollId, TransactionType, Amount, TransactionDate, BalanceAfter, AccountingTransactionId, Remarks, CreatedDate)
    SELECT l.LoanId, p.PayrollId, 'Installment', SUM(d.Amount), pp.EndDate, l.RemainingBalance, p.TransactionId, 'Back-filled by script 04', GETDATE()
    FROM payroll.PayrollDetails d
    INNER JOIN payroll.Payrolls p ON p.PayrollId = d.PayrollId
    INNER JOIN payroll.PayrollPeriods pp ON pp.PeriodId = p.PeriodId
    INNER JOIN payroll.EmployeeLoans l ON l.LoanId = TRY_CAST(REPLACE(d.Reference, 'Loan-', '') AS INT)
    WHERE d.Reference LIKE 'Loan-%' AND p.Status IN ('Approved','PartiallyPaid','Paid')
    GROUP BY l.LoanId, p.PayrollId, pp.EndDate, l.RemainingBalance, p.TransactionId;
END
GO

/* ----------------------------------------------------------------- I. Employee payment information */
IF OBJECT_ID(N'hr.EmployeePaymentInfo', N'U') IS NULL
    CREATE TABLE hr.EmployeePaymentInfo(
        EmployeeID           INT NOT NULL CONSTRAINT PK_EmployeePaymentInfo PRIMARY KEY
                                 CONSTRAINT FK_EmployeePaymentInfo_Employee REFERENCES hr.Employees(EmployeeID),
        PaymentMethod        NVARCHAR(20)  NOT NULL CONSTRAINT DF_EmployeePaymentInfo_Method DEFAULT ('Bank'),  -- Bank | Cash | MobileBanking | Cheque
        BankName             NVARCHAR(150) NULL,
        BranchName           NVARCHAR(150) NULL,
        AccountName          NVARCHAR(150) NULL,
        AccountNumber        NVARCHAR(50)  NULL,
        RoutingNumber        NVARCHAR(50)  NULL,
        MobileWalletProvider NVARCHAR(50)  NULL,
        MobileWalletNumber   NVARCHAR(30)  NULL,
        TaxIdentificationNo  NVARCHAR(50)  NULL,
        UpdatedDate          DATETIME NULL,
        UpdatedBy            UNIQUEIDENTIFIER NULL,
        CONSTRAINT CK_EmployeePaymentInfo_Method CHECK (PaymentMethod IN ('Bank','Cash','MobileBanking','Cheque'))
    );
GO

/* ----------------------------------------------------------------- J. Employee leaving information */
IF COL_LENGTH(N'hr.Employees', N'TerminationDate') IS NULL
    ALTER TABLE hr.Employees ADD TerminationDate DATE NULL, TerminationReason NVARCHAR(300) NULL;
GO

/* ----------------------------------------------------------------- K. Attendance source / corrections */
IF COL_LENGTH(N'hr.Attendance', N'Source') IS NULL
    ALTER TABLE hr.Attendance ADD Source NVARCHAR(20) NULL, UpdatedBy UNIQUEIDENTIFIER NULL, UpdatedDate DATETIME NULL;
GO
UPDATE hr.Attendance SET Source = 'Manual' WHERE Source IS NULL;
GO

PRINT 'Script 04 completed.';
GO
