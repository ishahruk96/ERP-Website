/* =====================================================================================
   STEP 1 - SCRIPT 01 : Accounting / Transaction / Report fixes
   -------------------------------------------------------------------------------------
   Run this script with your ERP database selected in SSMS (the original script names
   it [CRM]).  The script is idempotent - it can be executed more than once safely.

   What this script does
     1. Account.TransactionAdjustments  - links a reversal / correction journal to the
                                           original journal (previously the link only
                                           existed as free text in Description).
     2. Account.AccountMappings         - "default posting accounts" used by modules that
                                           post automatically (Payroll, Sales).  Configure
                                           the AccountID of every key from the UI:
                                           Account > Posting Setup.
     3. Check constraints on TransactionDetails (no negative amounts, a line can not be
        both debit and credit).  Created WITH NOCHECK so existing rows are not rejected.
     4. Re-creates the reporting views so that they
          - ignore soft-deleted detail lines (td.IsDeleted = 1)  -> previously counted
          - ignore lines of deleted / inactive transactions in vw_AccountBalances and
            vw_TrialBalance (the filter was on the LEFT JOIN, so rows were still summed)
          - ignore journals with Status = 'Rejected'
   ===================================================================================== */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- required for filtered indexes (SSMS default)
GO

/* -------------------------------------------------------------------------------------
   1. Account.TransactionAdjustments
   ------------------------------------------------------------------------------------- */
IF OBJECT_ID(N'[Account].[TransactionAdjustments]', N'U') IS NULL
BEGIN
    CREATE TABLE [Account].[TransactionAdjustments](
        [AdjustmentID]            BIGINT IDENTITY(1,1) NOT NULL,
        [OriginalTransactionID]   BIGINT         NOT NULL,
        [AdjustmentTransactionID] BIGINT         NOT NULL,
        [AdjustmentType]          NVARCHAR(20)   NOT NULL,   -- Reversal | Correction
        [Reason]                  NVARCHAR(500)  NULL,
        [OriginalStatus]          NVARCHAR(50)   NULL,       -- status of the original before adjustment (used when an adjustment is deleted)
        [Amount]                  DECIMAL(18,2)  NOT NULL CONSTRAINT [DF_TransactionAdjustments_Amount] DEFAULT (0),
        [Status]                  NVARCHAR(20)   NOT NULL CONSTRAINT [DF_TransactionAdjustments_Status] DEFAULT ('Posted'), -- Posted | Processed | Cancelled
        [CreatedDate]             DATETIME2(7)   NOT NULL CONSTRAINT [DF_TransactionAdjustments_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy]               UNIQUEIDENTIFIER NULL,
        [UpdatedDate]             DATETIME2(7)   NULL,
        [UpdatedBy]               UNIQUEIDENTIFIER NULL,
        CONSTRAINT [PK_TransactionAdjustments] PRIMARY KEY CLUSTERED ([AdjustmentID] ASC),
        CONSTRAINT [FK_TransactionAdjustments_Original]   FOREIGN KEY ([OriginalTransactionID])   REFERENCES [Account].[Transactions]([TransactionID]),
        CONSTRAINT [FK_TransactionAdjustments_Adjustment] FOREIGN KEY ([AdjustmentTransactionID]) REFERENCES [Account].[Transactions]([TransactionID]),
        CONSTRAINT [CK_TransactionAdjustments_Type] CHECK ([AdjustmentType] IN ('Reversal','Correction'))
    );
    CREATE NONCLUSTERED INDEX [IX_TransactionAdjustments_Original] ON [Account].[TransactionAdjustments]([OriginalTransactionID]);
    PRINT 'Created table Account.TransactionAdjustments';
END
GO

/* -------------------------------------------------------------------------------------
   2. Account.AccountMappings  (default posting accounts)
   ------------------------------------------------------------------------------------- */
IF OBJECT_ID(N'[Account].[AccountMappings]', N'U') IS NULL
BEGIN
    CREATE TABLE [Account].[AccountMappings](
        [MappingID]    INT IDENTITY(1,1) NOT NULL,
        [MappingKey]   NVARCHAR(50)  NOT NULL,
        [ModuleName]   NVARCHAR(50)  NOT NULL,
        [DisplayName]  NVARCHAR(150) NOT NULL,
        [Description]  NVARCHAR(300) NULL,
        [AccountID]    INT           NULL,
        [IsActive]     BIT           NOT NULL CONSTRAINT [DF_AccountMappings_IsActive] DEFAULT (1),
        [UpdatedDate]  DATETIME2(7)  NULL,
        [UpdatedBy]    UNIQUEIDENTIFIER NULL,
        CONSTRAINT [PK_AccountMappings] PRIMARY KEY CLUSTERED ([MappingID] ASC),
        CONSTRAINT [UQ_AccountMappings_Key] UNIQUE ([MappingKey]),
        CONSTRAINT [FK_AccountMappings_Accounts] FOREIGN KEY ([AccountID]) REFERENCES [Account].[Accounts]([AccountID])
    );
    PRINT 'Created table Account.AccountMappings';
END
GO

;WITH src(MappingKey, ModuleName, DisplayName, Description) AS (
    SELECT N'PAYROLL_SALARY_EXPENSE',   N'Payroll', N'Salary Expense',              N'Debited with gross salary when a payroll is approved.' UNION ALL
    SELECT N'PAYROLL_SALARY_PAYABLE',   N'Payroll', N'Salary Payable',              N'Credited with net salary on approval, debited on payment.' UNION ALL
    SELECT N'PAYROLL_DEDUCTION_PAYABLE',N'Payroll', N'Payroll Deductions Payable',  N'Credited with deductions (tax, PF ...) when the component has no own account head.' UNION ALL
    SELECT N'PAYROLL_EMPLOYEE_LOAN',    N'Payroll', N'Employee Loans & Advances',   N'Asset account credited with loan installments recovered from salary.' UNION ALL
    SELECT N'PAYROLL_PAYMENT_ACCOUNT',  N'Payroll', N'Salary Payment (Cash/Bank)',  N'Cash / bank account credited when salaries are paid.' UNION ALL
    SELECT N'SALES_RECEIVABLE',         N'Sales',   N'Accounts Receivable',         N'Debited by sales invoices, credited by receipts / credit notes (customer can override).' UNION ALL
    SELECT N'SALES_REVENUE',            N'Sales',   N'Sales Revenue',               N'Credited by sales invoices (product can override).' UNION ALL
    SELECT N'SALES_TAX_OUTPUT',         N'Sales',   N'Output Tax / VAT Payable',    N'Credited with tax on sales invoices.' UNION ALL
    SELECT N'SALES_DISCOUNT',           N'Sales',   N'Sales Discount',              N'Debited with invoice level discounts.' UNION ALL
    SELECT N'SALES_RETURNS',            N'Sales',   N'Sales Returns & Allowances',  N'Debited by sales returns / credit notes.' UNION ALL
    SELECT N'SALES_FREIGHT',            N'Sales',   N'Freight / Shipping Income',   N'Credited with shipping charges billed on invoices.' UNION ALL
    SELECT N'SALES_DEPOSIT_ACCOUNT',    N'Sales',   N'Default Receipt Account',     N'Default cash / bank account debited by customer receipts.'
)
INSERT INTO [Account].[AccountMappings](MappingKey, ModuleName, DisplayName, Description)
SELECT s.MappingKey, s.ModuleName, s.DisplayName, s.Description
FROM src s
WHERE NOT EXISTS (SELECT 1 FROM [Account].[AccountMappings] m WHERE m.MappingKey = s.MappingKey);
GO

/* -------------------------------------------------------------------------------------
   3. TransactionDetails data rules (WITH NOCHECK => existing rows are not validated)
   ------------------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_TransactionDetails_Amounts')
BEGIN
    ALTER TABLE [Account].[TransactionDetails] WITH NOCHECK
        ADD CONSTRAINT [CK_TransactionDetails_Amounts]
        CHECK ([Debit] >= 0 AND [Credit] >= 0 AND NOT ([Debit] > 0 AND [Credit] > 0));
    PRINT 'Added CK_TransactionDetails_Amounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TransactionDetails_Transaction' AND object_id = OBJECT_ID(N'[Account].[TransactionDetails]'))
    CREATE NONCLUSTERED INDEX [IX_TransactionDetails_Transaction] ON [Account].[TransactionDetails]([TransactionID]) INCLUDE ([AccountID],[Debit],[Credit],[IsDeleted]);
GO

/* -------------------------------------------------------------------------------------
   4. Reporting views
   ------------------------------------------------------------------------------------- */

-- Journal entries (adds Status column, excludes rejected journals)
CREATE OR ALTER VIEW [Account].[vw_JournalEntries]
AS
SELECT td.DetailID, t.TransactionID, t.TransactionDate, t.Description, t.ReferenceNumber, a.AccountID, a.AccountName, a.AccountCode,
       ah.HeadID, ah.HeadName, at.AccountTypeID, at.TypeName, at.NormalBalance, p.ProjectID, p.Name AS ProjectName,
       o.OrganizationID, o.Name AS OrganizationName, td.Debit, td.Credit, t.CreatedDate,
       CASE WHEN td.Debit > 0 THEN 'Debit' WHEN td.Credit > 0 THEN 'Credit' END AS EntryType,
       ROW_NUMBER() OVER (ORDER BY t.TransactionDate DESC, t.TransactionID DESC) AS RowNum,
       t.Status
FROM [Account].[TransactionDetails] td
INNER JOIN [Account].[Transactions]  t  ON td.TransactionID = t.TransactionID
INNER JOIN [Account].[Accounts]      a  ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads]  ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes]  at ON ah.AccountTypeID = at.AccountTypeID
INNER JOIN [Account].[Projects]      p  ON t.ProjectID = p.ProjectID
INNER JOIN [Account].[Organizations] o  ON t.OrganizationID = o.OrganizationID
WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0
  AND ISNULL(t.Status, '') <> 'Rejected'
  AND a.IsDeleted = 0 AND p.IsDeleted = 0 AND o.IsDeleted = 0;
GO

-- Account balances: detail rows are only counted when the parent transaction is valid
CREATE OR ALTER VIEW [dbo].[vw_AccountBalances]
AS
SELECT
    a.AccountID, a.AccountName, a.AccountCode, ah.HeadName AS Category, at.TypeName, at.NormalBalance,
    ISNULL(SUM(CASE WHEN at.NormalBalance = 'D' THEN x.Debit - x.Credit ELSE x.Credit - x.Debit END), 0) AS Balance,
    a.ProjectId, a.CompanyId
FROM [Account].[Accounts] a
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
LEFT JOIN (
    SELECT td.AccountID, td.Debit, td.Credit
    FROM [Account].[TransactionDetails] td
    INNER JOIN [Account].[Transactions] t ON td.TransactionID = t.TransactionID
    WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
) x ON x.AccountID = a.AccountID
WHERE a.IsActive = 1 AND a.IsDeleted = 0
GROUP BY a.AccountID, a.AccountName, a.AccountCode, ah.HeadName, at.TypeName, at.NormalBalance, a.ProjectId, a.CompanyId;
GO

CREATE OR ALTER VIEW [dbo].[vw_TrialBalance]
AS
SELECT
    a.AccountID, a.AccountName, ah.HeadName AS Category, at.NormalBalance,
    ISNULL(SUM(x.Debit), 0)  AS TotalDebit,
    ISNULL(SUM(x.Credit), 0) AS TotalCredit,
    CASE WHEN at.NormalBalance = 'D' THEN ISNULL(SUM(x.Debit - x.Credit), 0)
         ELSE ISNULL(SUM(x.Credit - x.Debit), 0) END AS NetBalance,
    a.ProjectId, a.CompanyId
FROM [Account].[Accounts] a
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
LEFT JOIN (
    SELECT td.AccountID, td.Debit, td.Credit
    FROM [Account].[TransactionDetails] td
    INNER JOIN [Account].[Transactions] t ON td.TransactionID = t.TransactionID
    WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
) x ON x.AccountID = a.AccountID
WHERE a.IsActive = 1 AND a.IsDeleted = 0
GROUP BY a.AccountID, a.AccountName, ah.HeadName, at.NormalBalance, a.ProjectId, a.CompanyId;
GO

CREATE OR ALTER VIEW [Account].[vw_GeneralLedger]
AS
SELECT
    t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description AS TransactionDescription,
    t.OrganizationID, t.ProjectID, a.AccountID, a.AccountName, a.AccountCode, ah.HeadName, at.TypeName, at.NormalBalance,
    td.Debit, td.Credit,
    ROW_NUMBER() OVER (PARTITION BY a.AccountID ORDER BY t.TransactionDate, t.TransactionID) AS RowNum,
    SUM(CASE WHEN at.NormalBalance = 'D' THEN td.Debit - td.Credit ELSE td.Credit - td.Debit END)
        OVER (PARTITION BY a.AccountID ORDER BY t.TransactionDate, t.TransactionID, td.DetailID ROWS UNBOUNDED PRECEDING) AS RunningBalance
FROM [Account].[Transactions] t
INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
  AND a.IsDeleted = 0;
GO

CREATE OR ALTER VIEW [dbo].[vw_GeneralLedgerWithRunningBalance]
AS
SELECT
    t.TransactionID, t.TransactionDate, t.ReferenceNumber, t.Description AS TransactionDescription,
    t.OrganizationID, t.ProjectID, a.AccountID, a.AccountName, a.AccountCode, ah.HeadName, at.TypeName, at.NormalBalance,
    td.Debit, td.Credit,
    ROW_NUMBER() OVER (PARTITION BY a.AccountID ORDER BY t.TransactionDate, t.TransactionID) AS RowNum,
    SUM(td.Debit - td.Credit)
        OVER (PARTITION BY a.AccountID ORDER BY t.TransactionDate, t.TransactionID, td.DetailID ROWS UNBOUNDED PRECEDING) AS RunningBalance
FROM [Account].[Transactions] t
INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
  AND a.IsDeleted = 0;
GO

CREATE OR ALTER VIEW [dbo].[vw_CashFlow_Operating]
AS
SELECT t.OrganizationID, t.ProjectID, t.TransactionDate, td.AccountID, a.AccountName, ah.HeadName, at.TypeName, td.Debit, td.Credit,
    CASE
        WHEN ah.HeadName = 'Revenue'             THEN td.Credit - td.Debit
        WHEN ah.HeadName = 'Expense'             THEN td.Debit - td.Credit
        WHEN ah.HeadName = 'Accounts Receivable' THEN td.Debit - td.Credit
        WHEN ah.HeadName = 'Inventory'           THEN td.Debit - td.Credit
        WHEN ah.HeadName = 'Accounts Payable'    THEN td.Credit - td.Debit
        ELSE 0
    END AS NetAmount
FROM [Account].[Transactions] t
INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
INNER JOIN [Account].[AccountTypes] at ON ah.AccountTypeID = at.AccountTypeID
WHERE ah.HeadName IN ('Revenue', 'Expense', 'Accounts Receivable', 'Inventory', 'Accounts Payable')
  AND t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected';
GO

CREATE OR ALTER VIEW [dbo].[vw_CashFlow_Investing]
AS
SELECT t.OrganizationID, t.ProjectID, t.TransactionDate, td.AccountID, a.AccountName, ah.HeadName, td.Debit, td.Credit,
       td.Debit - td.Credit AS NetAmount
FROM [Account].[Transactions] t
INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
WHERE ah.HeadName IN ('Equipment', 'Fixed Assets', 'Investments')
  AND t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected';
GO

CREATE OR ALTER VIEW [dbo].[vw_CashFlow_Financing]
AS
SELECT t.OrganizationID, t.ProjectID, t.TransactionDate, td.AccountID, a.AccountName, ah.HeadName, td.Debit, td.Credit,
    CASE
        WHEN ah.HeadName = 'Long-Term Debt' THEN td.Credit - td.Debit
        WHEN ah.HeadName = 'Loan' THEN CASE WHEN a.AccountName LIKE '%Repayment%' THEN td.Debit - td.Credit ELSE td.Credit - td.Debit END
        WHEN ah.HeadName = 'Dividend' THEN td.Debit - td.Credit
        WHEN ah.HeadName = 'Capital'  THEN td.Credit - td.Debit
        ELSE td.Credit - td.Debit
    END AS NetAmount
FROM [Account].[Transactions] t
INNER JOIN [Account].[TransactionDetails] td ON t.TransactionID = td.TransactionID
INNER JOIN [Account].[Accounts] a ON td.AccountID = a.AccountID
INNER JOIN [Account].[AccountHeads] ah ON a.HeadID = ah.HeadID
WHERE ah.HeadName IN ('Long-Term Debt', 'Loan', 'Dividend', 'Capital')
  AND t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected';
GO

CREATE OR ALTER VIEW [dbo].[vw_CashFlow_All]
AS
SELECT t.OrganizationID, t.ProjectID, t.TransactionDate, ah.HeadID, ah.HeadName, a.AccountName, at.TypeName,
    CASE
        WHEN at.TypeName IN ('Revenue', 'Expense') THEN 'Operating'
        WHEN at.TypeName = 'Asset' AND (LOWER(ah.HeadName) LIKE '%equipment%' OR LOWER(ah.HeadName) LIKE '%fixed%' OR LOWER(ah.HeadName) LIKE '%investment%') THEN 'Investing'
        WHEN at.TypeName = 'Asset' THEN 'Operating'
        WHEN at.TypeName = 'Liability' AND (LOWER(REPLACE(ah.HeadName, '-', ' ')) LIKE '% loan%' OR LOWER(REPLACE(ah.HeadName, '-', ' ')) LIKE '% debt%') THEN 'Financing'
        WHEN at.TypeName = 'Liability' THEN 'Operating'
        WHEN at.TypeName = 'Equity' THEN 'Financing'
        ELSE 'Operating'
    END AS CashFlowCategory,
    SUM(td.Debit) AS TotalDebit, SUM(td.Credit) AS TotalCredit,
    SUM(CASE
            WHEN at.TypeName = 'Revenue'   THEN td.Credit - td.Debit
            WHEN at.TypeName = 'Expense'   THEN td.Debit - td.Credit
            WHEN at.TypeName = 'Asset'     THEN td.Debit - td.Credit
            WHEN at.TypeName = 'Liability' THEN td.Credit - td.Debit
            WHEN at.TypeName = 'Equity'    THEN td.Credit - td.Debit
            ELSE 0 END) AS NetAmount
FROM Account.Transactions t
INNER JOIN Account.TransactionDetails td ON t.TransactionID = td.TransactionID
INNER JOIN Account.Accounts a ON td.AccountID = a.AccountID
INNER JOIN Account.AccountHeads ah ON a.HeadID = ah.HeadID
INNER JOIN Account.AccountTypes at ON ah.AccountTypeID = at.AccountTypeID
WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
GROUP BY t.OrganizationID, t.ProjectID, t.TransactionDate, ah.HeadID, ah.HeadName, a.AccountName, at.TypeName,
    CASE
        WHEN at.TypeName IN ('Revenue', 'Expense') THEN 'Operating'
        WHEN at.TypeName = 'Asset' AND (LOWER(ah.HeadName) LIKE '%equipment%' OR LOWER(ah.HeadName) LIKE '%fixed%' OR LOWER(ah.HeadName) LIKE '%investment%') THEN 'Investing'
        WHEN at.TypeName = 'Asset' THEN 'Operating'
        WHEN at.TypeName = 'Liability' AND (LOWER(REPLACE(ah.HeadName, '-', ' ')) LIKE '% loan%' OR LOWER(REPLACE(ah.HeadName, '-', ' ')) LIKE '% debt%') THEN 'Financing'
        WHEN at.TypeName = 'Liability' THEN 'Operating'
        WHEN at.TypeName = 'Equity' THEN 'Financing'
        ELSE 'Operating'
    END;
GO

CREATE OR ALTER FUNCTION [dbo].[fn_CashFlowReport]
(
    @OrganizationID INT = NULL,
    @ProjectID INT = NULL,
    @StartDate DATE = NULL,
    @EndDate DATE = NULL
)
RETURNS TABLE
AS
RETURN
(
    SELECT t.OrganizationID, t.ProjectID, ah.HeadID, ah.HeadName, at.TypeName,
        CASE
            WHEN at.TypeName IN ('Revenue', 'Expense') THEN 'Operating'
            WHEN at.TypeName = 'Asset' AND (LOWER(ah.HeadName) LIKE '%equipment%' OR LOWER(ah.HeadName) LIKE '%fixed%' OR LOWER(ah.HeadName) LIKE '%investment%') THEN 'Investing'
            WHEN at.TypeName = 'Asset' THEN 'Operating'
            WHEN at.TypeName = 'Liability' AND (LOWER(REPLACE(ah.HeadName,'-',' ')) LIKE '% loan%' OR LOWER(REPLACE(ah.HeadName,'-',' ')) LIKE '% debt%') THEN 'Financing'
            WHEN at.TypeName = 'Liability' THEN 'Operating'
            WHEN at.TypeName = 'Equity' THEN 'Financing'
            ELSE 'Operating'
        END AS CashFlowCategory,
        SUM(td.Debit) AS TotalDebit, SUM(td.Credit) AS TotalCredit,
        SUM(CASE
                WHEN at.TypeName = 'Revenue'   THEN td.Credit - td.Debit
                WHEN at.TypeName = 'Expense'   THEN td.Debit - td.Credit
                WHEN at.TypeName = 'Asset'     THEN td.Debit - td.Credit
                WHEN at.TypeName = 'Liability' THEN td.Credit - td.Debit
                WHEN at.TypeName = 'Equity'    THEN td.Credit - td.Debit
                ELSE 0 END) AS NetAmount
    FROM Account.Transactions t
    INNER JOIN Account.TransactionDetails td ON t.TransactionID = td.TransactionID
    INNER JOIN Account.Accounts a ON td.AccountID = a.AccountID
    INNER JOIN Account.AccountHeads ah ON a.HeadID = ah.HeadID
    INNER JOIN Account.AccountTypes at ON ah.AccountTypeID = at.AccountTypeID
    WHERE t.IsActive = 1 AND t.IsDeleted = 0 AND td.IsDeleted = 0 AND ISNULL(t.Status, '') <> 'Rejected'
      AND (@OrganizationID IS NULL OR t.OrganizationID = @OrganizationID)
      AND (@ProjectID IS NULL OR t.ProjectID = @ProjectID)
      AND (@StartDate IS NULL OR t.TransactionDate >= @StartDate)
      AND (@EndDate IS NULL OR t.TransactionDate < DATEADD(DAY, 1, @EndDate))
    GROUP BY t.OrganizationID, t.ProjectID, ah.HeadID, ah.HeadName, at.TypeName,
        CASE
            WHEN at.TypeName IN ('Revenue', 'Expense') THEN 'Operating'
            WHEN at.TypeName = 'Asset' AND (LOWER(ah.HeadName) LIKE '%equipment%' OR LOWER(ah.HeadName) LIKE '%fixed%' OR LOWER(ah.HeadName) LIKE '%investment%') THEN 'Investing'
            WHEN at.TypeName = 'Asset' THEN 'Operating'
            WHEN at.TypeName = 'Liability' AND (LOWER(REPLACE(ah.HeadName,'-',' ')) LIKE '% loan%' OR LOWER(REPLACE(ah.HeadName,'-',' ')) LIKE '% debt%') THEN 'Financing'
            WHEN at.TypeName = 'Liability' THEN 'Operating'
            WHEN at.TypeName = 'Equity' THEN 'Financing'
            ELSE 'Operating'
        END
);
GO

PRINT 'Script 01 completed.';
GO
