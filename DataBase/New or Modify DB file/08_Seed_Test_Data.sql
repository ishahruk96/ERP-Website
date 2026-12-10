/* =====================================================================================
   SCRIPT 08 : Seed realistic test data  -  FOR A SEPARATE TEST DATABASE ONLY
   -------------------------------------------------------------------------------------
   Loads a small, relationally consistent data set for every module and role. Run it on an
   EMPTY business data set: run script 07 first (it stops if employees, payrolls, customers,
   journals ... already exist).

   !!  NEVER run this on the live / production database.                                  !!
   !!  It refuses master / model / msdb / tempdb and databases named CRM, ERP or ERPdb,    !!
   !!  and only runs when @ConfirmDatabase below equals the current database.             !!

   PRE-CONDITIONS (checked; the script stops with a clear message, nothing is changed):
     * an active Organization + Project (the app uses the first active project)
     * Posting Setup: all 12 posting keys (PAYROLL_* and SALES_*) mapped to an active account
     * the roles SuperAdmin, OrgAdmin, HR, Accountant, Auditor, PayrollPreparer,
       PayrollReviewer, PayrollApprover and User exist
   No table / column / ID is assumed: accounts come from Account.AccountMappings, roles and
   components are looked up by name, every new row's ID is read back after the insert.

   WHAT IS ADDED
     Users (one role each, password = @SeedPassword; an existing user name is left unchanged):
       seed.orgadmin (OrgAdmin)  seed.hr (HR)  seed.preparer (PayrollPreparer)
       seed.reviewer (PayrollReviewer)  seed.approver (PayrollApprover)
       seed.accountant, seed.accountant2 (Accountant)  seed.auditor (Auditor)
       seed.sales1, seed.sales2 (User - sales data entry)
       The existing SuperAdmin account is used as it is (no extra SuperAdmin is created).
     HR       2 locations, 6 departments, 12 designations, 12 employees (one has left, one
              joined mid-month), payment / bank details, 6 holidays, leave requests
              (approved / pending / rejected), attendance 1-8 Dec 2026, 3 job postings,
              4 applicants, 2 interviews. Leave types are re-used by name (added if missing).
     Payroll  salary components re-used by name (added if missing), salary structures (with
              one salary revision), periods Oct 2026 (paid), Nov 2026 (paid / partly paid /
              approved), Dec 2026 (draft / pending review / pending approval / rejected),
              Jan 2027 (draft, empty); loans: active loan, advance fully recovered, pending
              advance, rejected loan - with disbursement and installment ledger.
              Payrolls follow the real workflow: prepared + submitted by seed.preparer,
              reviewed by seed.reviewer, approved by seed.approver (accrual journal posted),
              paid by seed.accountant (payment journal posted) - with the audit trail.
     Journals all automatic journals exactly as the application posts them (PAY-, SALPAY-,
              LOAN-, INV-, RCPT-, CN-) and manual journals in every status (approved,
              pending approval, rejected, draft) - each with a recorded creator.
     Sales    3 customer groups, 2 salespersons, 6 products, 5 customers with addresses,
              2 price rules, 4 quotations (draft / sent / converted / rejected), 3 orders
              (draft / confirmed / closed), 2 deliveries, 4 invoices (draft / posted /
              partly paid / paid), 3 receipts (allocated, partly allocated, unallocated
              advance), 1 posted credit note, 1 sales commission.

   SAFETY: one transaction (SET XACT_ABORT ON + TRY/CATCH, rollback + re-raise on any error);
   the result is verified inside the transaction (balanced journals, payroll / loan / invoice
   / payment totals) before COMMIT.

   HOW TO RUN (SSMS): connect to the TEST database, set @ConfirmDatabase (and optionally
   @SeedPassword), execute.  sqlcmd: sqlcmd -S <server> -d <TestDb> -E -I -b -i "08_Seed_Test_Data.sql"
   ===================================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

DECLARE @ConfirmDatabase SYSNAME      = N'';            -- <<< type the name of the TEST database here
DECLARE @db SYSNAME = DB_NAME();
DECLARE @SeedPassword    NVARCHAR(64) = N'Seed@2026';   -- password of the NEW seed users (ASCII, at least 8 characters)

/* ================================================================ 0. guards / pre-conditions */
IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb', N'CRM', N'ERP', N'ERPdb')
BEGIN
    RAISERROR(N'Script 08 refuses to run on database [%s] (system or live database name). Nothing was changed.', 16, 1, @db);
    RETURN;
END
IF ISNULL(@ConfirmDatabase, N'') <> DB_NAME()
BEGIN
    RAISERROR(N'Set @ConfirmDatabase to the name of the current TEST database ([%s]) to confirm. Nothing was changed.', 16, 1, @db);
    RETURN;
END
IF @SeedPassword IS NULL OR LEN(@SeedPassword) < 8 OR @SeedPassword COLLATE Latin1_General_BIN LIKE N'%[^!-~]%'
BEGIN
    RAISERROR(N'@SeedPassword must have at least 8 characters, printable ASCII without spaces. Nothing was changed.', 16, 1);
    RETURN;
END
IF OBJECT_ID(N'sales.SalesInvoices', N'U') IS NULL OR OBJECT_ID(N'payroll.LoanTransactions', N'U') IS NULL
   OR OBJECT_ID(N'hr.EmployeePaymentInfo', N'U') IS NULL OR OBJECT_ID(N'Account.AccountMappings', N'U') IS NULL
   OR OBJECT_ID(N'security.AuditLogs', N'U') IS NULL
BEGIN
    RAISERROR(N'This database does not have the ERP schema of scripts 01-04. Nothing was changed.', 16, 1);
    RETURN;
END
IF EXISTS (SELECT 1 FROM hr.Employees) OR EXISTS (SELECT 1 FROM hr.Departments) OR EXISTS (SELECT 1 FROM hr.Designations)
   OR EXISTS (SELECT 1 FROM hr.Locations) OR EXISTS (SELECT 1 FROM hr.Holidays) OR EXISTS (SELECT 1 FROM hr.JobPostings)
   OR EXISTS (SELECT 1 FROM payroll.PayrollPeriods) OR EXISTS (SELECT 1 FROM payroll.Payrolls) OR EXISTS (SELECT 1 FROM payroll.EmployeeLoans)
   OR EXISTS (SELECT 1 FROM payroll.EmployeeSalaryStructures)
   OR EXISTS (SELECT 1 FROM sales.CustomerGroups) OR EXISTS (SELECT 1 FROM sales.Customers) OR EXISTS (SELECT 1 FROM sales.Products)
   OR EXISTS (SELECT 1 FROM sales.Salespersons) OR EXISTS (SELECT 1 FROM sales.SalesQuotations) OR EXISTS (SELECT 1 FROM sales.SalesOrders)
   OR EXISTS (SELECT 1 FROM sales.SalesInvoices) OR EXISTS (SELECT 1 FROM sales.CustomerPayments) OR EXISTS (SELECT 1 FROM sales.SalesReturns)
   OR EXISTS (SELECT 1 FROM Account.Transactions)
BEGIN
    RAISERROR(N'Business data already exists (employees, payroll, sales or journals). Run script 07 first on this TEST database. Nothing was changed.', 16, 1);
    RETURN;
END

/* organization / project exactly as the application chooses it (AccountMappingRepository.GetDefaultOrganizationProjectAsync) */
DECLARE @Org INT, @Proj INT;
SELECT TOP 1 @Org = p.OrganizationID, @Proj = p.ProjectID
FROM Account.Projects p
JOIN Account.Organizations o ON o.OrganizationID = p.OrganizationID
WHERE p.IsActive = 1 AND p.IsDeleted = 0 AND o.IsActive = 1 AND o.IsDeleted = 0
ORDER BY p.ProjectID;
IF @Org IS NULL
BEGIN
    RAISERROR(N'No active organization / project found (Account > Organization / Project). Nothing was changed.', 16, 1);
    RETURN;
END

/* posting setup */
DECLARE @map TABLE (MappingKey NVARCHAR(50) PRIMARY KEY, AccountID INT NULL);
INSERT @map (MappingKey) VALUES
 (N'PAYROLL_SALARY_EXPENSE'), (N'PAYROLL_SALARY_PAYABLE'), (N'PAYROLL_DEDUCTION_PAYABLE'), (N'PAYROLL_EMPLOYEE_LOAN'),
 (N'PAYROLL_PAYMENT_ACCOUNT'), (N'SALES_RECEIVABLE'), (N'SALES_REVENUE'), (N'SALES_TAX_OUTPUT'), (N'SALES_DISCOUNT'),
 (N'SALES_RETURNS'), (N'SALES_FREIGHT'), (N'SALES_DEPOSIT_ACCOUNT');
UPDATE m SET AccountID = a.AccountID
FROM @map m
JOIN Account.AccountMappings am ON am.MappingKey = m.MappingKey AND am.IsActive = 1
JOIN Account.Accounts a ON a.AccountID = am.AccountID AND a.IsActive = 1 AND a.IsDeleted = 0;
DECLARE @missingKeys NVARCHAR(2000);
SELECT @missingKeys = STUFF((SELECT N', ' + MappingKey FROM @map WHERE AccountID IS NULL ORDER BY MappingKey
                             FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'');
IF @missingKeys IS NOT NULL
BEGIN
    RAISERROR(N'Posting Setup is incomplete - no active account for: %s (Account > Posting Setup). Nothing was changed.', 16, 1, @missingKeys);
    RETURN;
END
DECLARE @aSalExp  INT = (SELECT AccountID FROM @map WHERE MappingKey = N'PAYROLL_SALARY_EXPENSE'),
        @aSalPay  INT = (SELECT AccountID FROM @map WHERE MappingKey = N'PAYROLL_SALARY_PAYABLE'),
        @aDedPay  INT = (SELECT AccountID FROM @map WHERE MappingKey = N'PAYROLL_DEDUCTION_PAYABLE'),
        @aEmpLoan INT = (SELECT AccountID FROM @map WHERE MappingKey = N'PAYROLL_EMPLOYEE_LOAN'),
        @aPayAcct INT = (SELECT AccountID FROM @map WHERE MappingKey = N'PAYROLL_PAYMENT_ACCOUNT'),
        @aRecv    INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_RECEIVABLE'),
        @aRev     INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_REVENUE'),
        @aVat     INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_TAX_OUTPUT'),
        @aDisc    INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_DISCOUNT'),
        @aRet     INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_RETURNS'),
        @aFreight INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_FREIGHT'),
        @aDeposit INT = (SELECT AccountID FROM @map WHERE MappingKey = N'SALES_DEPOSIT_ACCOUNT');

/* roles */
DECLARE @missingRoles NVARCHAR(2000);
SELECT @missingRoles = STUFF((SELECT N', ' + v.r FROM (VALUES (N'SuperAdmin'), (N'OrgAdmin'), (N'HR'), (N'Accountant'), (N'Auditor'),
        (N'PayrollPreparer'), (N'PayrollReviewer'), (N'PayrollApprover'), (N'User')) v(r)
        WHERE NOT EXISTS (SELECT 1 FROM security.aspnet_Roles x WHERE x.LoweredRoleName = LOWER(v.r))
        FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'');
IF @missingRoles IS NOT NULL
BEGIN
    RAISERROR(N'Role(s) missing: %s (run script 04). Nothing was changed.', 16, 1, @missingRoles);
    RETURN;
END
DECLARE @App UNIQUEIDENTIFIER = (SELECT TOP 1 ApplicationId FROM security.aspnet_Roles WHERE LoweredRoleName = N'superadmin');

/* accounts for the manual journals (optional): an Equity account and a non-posting-setup Expense account (rent preferred) */
DECLARE @aEquity INT, @aOfficeExp INT;
SELECT TOP 1 @aEquity = a.AccountID
FROM Account.Accounts a JOIN Account.AccountHeads h ON h.HeadID = a.HeadID JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
WHERE t.TypeName = N'Equity' AND a.IsActive = 1 AND a.IsDeleted = 0 AND h.IsActive = 1 AND h.IsDeleted = 0
ORDER BY a.AccountCode, a.AccountID;
SELECT TOP 1 @aOfficeExp = a.AccountID
FROM Account.Accounts a JOIN Account.AccountHeads h ON h.HeadID = a.HeadID JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
WHERE t.TypeName = N'Expense' AND a.IsActive = 1 AND a.IsDeleted = 0 AND h.IsActive = 1 AND h.IsDeleted = 0
  AND NOT EXISTS (SELECT 1 FROM Account.AccountMappings m WHERE m.AccountID = a.AccountID)
ORDER BY CASE WHEN a.AccountName LIKE N'%rent%' OR h.HeadName LIKE N'%rent%' THEN 0 ELSE 1 END, a.AccountCode, a.AccountID;

/* ================================================================ working tables */
DECLARE @users TABLE (Seq INT IDENTITY(1,1) PRIMARY KEY, UserName NVARCHAR(256) NOT NULL, RoleName NVARCHAR(256) NOT NULL,
                      Email NVARCHAR(256) NOT NULL, UserId UNIQUEIDENTIFIER NULL, Result NVARCHAR(60) NULL);
DECLARE @emp TABLE (No INT PRIMARY KEY, Code NVARCHAR(50), FirstName NVARCHAR(100), LastName NVARCHAR(100), Gender NVARCHAR(10), DOB DATE,
                    Phone NVARCHAR(50), Hire DATE, Dept NVARCHAR(100), Desig NVARCHAR(100), Loc NVARCHAR(100), SupNo INT NULL, UserName NVARCHAR(256) NULL,
                    TermDate DATE NULL, TermReason NVARCHAR(300) NULL, PayMethod NVARCHAR(20), BankName NVARCHAR(150) NULL, Branch NVARCHAR(150) NULL,
                    AcctNo NVARCHAR(50) NULL, Routing NVARCHAR(50) NULL, Wallet NVARCHAR(50) NULL, WalletNo NVARCHAR(30) NULL, TIN NVARCHAR(50) NULL,
                    EmployeeID INT NULL);
DECLARE @comp TABLE (CKey NVARCHAR(20) PRIMARY KEY, Name NVARCHAR(100), ComponentType VARCHAR(10), IsFixed BIT, IsTaxable BIT, ComponentId INT NULL);
DECLARE @lt TABLE (Name NVARCHAR(100) PRIMARY KEY, MaxDays INT, IsPaid BIT, LeaveTypeID INT NULL);
DECLARE @per TABLE (Name NVARCHAR(50) PRIMARY KEY, StartDate DATE, EndDate DATE, CreatedOn DATETIME, tGen DATETIME NULL, tSubmit DATETIME NULL,
                    tReview DATETIME NULL, tApprove DATETIME NULL, PayDate DATE NULL, tPay DATETIME NULL, PayRef NVARCHAR(100) NULL, PeriodId INT NULL);
DECLARE @plan TABLE (Seq INT IDENTITY(1,1) PRIMARY KEY, PeriodName NVARCHAR(50), EmpNo INT, Target VARCHAR(20), PayAmount DECIMAL(18,2) NULL,
                     Reason NVARCHAR(500) NULL, PayrollId INT NULL);
DECLARE @loan TABLE (LKey INT PRIMARY KEY, EmpNo INT, LoanType VARCHAR(10), Principal DECIMAL(18,2), Installment DECIMAL(18,2), StartDate DATE, EndDate DATE NULL,
                     Status VARCHAR(20), CreatedAt DATETIME, DecidedAt DATETIME NULL, Reason NVARCHAR(300) NULL, LoanId INT NULL);
DECLARE @jh TABLE (JNo INT IDENTITY(1,1) PRIMARY KEY, TransactionDate DATE NOT NULL, ReferenceNumber NVARCHAR(50) NOT NULL, Description NVARCHAR(255) NULL,
                   Status NVARCHAR(50) NOT NULL, CreatedBy UNIQUEIDENTIFIER NOT NULL, CreatedDate DATETIME NOT NULL, UpdatedBy UNIQUEIDENTIFIER NULL,
                   UpdatedDate DATETIME NULL, TransactionID BIGINT NULL);
DECLARE @jd TABLE (Seq INT IDENTITY(1,1) PRIMARY KEY, JNo INT NOT NULL, AccountID INT NULL, Debit DECIMAL(18,2) NOT NULL, Credit DECIMAL(18,2) NOT NULL);
DECLARE @jref TABLE (JNo INT NOT NULL, RefTable NVARCHAR(60) NOT NULL, RefId BIGINT NOT NULL);
DECLARE @newIds TABLE (Id BIGINT NOT NULL);
DECLARE @seq TABLE (DocumentType NVARCHAR(30) PRIMARY KEY, Prefix NVARCHAR(10), PadLength INT, Used INT);
DECLARE @prod TABLE (PKey INT PRIMARY KEY, Name NVARCHAR(200), Description NVARCHAR(500), ProductType NVARCHAR(20), UoM NVARCHAR(20), Price DECIMAL(18,2),
                     TaxPct DECIMAL(5,2), Code NVARCHAR(30) NULL, ProductID INT NULL);
DECLARE @cust TABLE (CKey INT PRIMARY KEY, Name NVARCHAR(200), GroupName NVARCHAR(100), Contact NVARCHAR(150), Email NVARCHAR(150), Phone NVARCHAR(50),
                     Mobile NVARCHAR(50), TaxNo NVARCHAR(50), CreditLimit DECIMAL(18,2), Terms INT, SPNo INT, Notes NVARCHAR(500),
                     BillLine NVARCHAR(200), BillCity NVARCHAR(100), BillPost NVARCHAR(20), ShipLine NVARCHAR(200) NULL, ShipCity NVARCHAR(100) NULL,
                     ShipPost NVARCHAR(20) NULL, Code NVARCHAR(30) NULL, CustomerID INT NULL);
DECLARE @sp TABLE (EmpNo INT PRIMARY KEY, Pct DECIMAL(5,2), Target DECIMAL(18,2), SalespersonID INT NULL);
DECLARE @doc TABLE (DocKey NVARCHAR(10) PRIMARY KEY, DocType NVARCHAR(30), SeqNo INT, Number NVARCHAR(30) NULL, DocDate DATE, DueDate DATE NULL,
                    CustKey INT, SPNo INT NULL, Status NVARCHAR(20), HeaderDisc DECIMAL(18,2) NOT NULL DEFAULT 0, Ship DECIMAL(18,2) NOT NULL DEFAULT 0,
                    RefKey NVARCHAR(10) NULL, Extra NVARCHAR(300) NULL, Extra2 NVARCHAR(300) NULL, Notes NVARCHAR(1000) NULL,
                    CreatedBy UNIQUEIDENTIFIER NULL, CreatedAt DATETIME, ActBy UNIQUEIDENTIFIER NULL, ActAt DATETIME NULL, DbId INT NULL);
DECLARE @dl TABLE (DocKey NVARCHAR(10), LineNum INT, PKey INT, Qty DECIMAL(18,3), UnitPrice DECIMAL(18,2), DiscPct DECIMAL(5,2), TaxPct DECIMAL(5,2) NULL,
                   SrcLineNum INT NULL, Gross DECIMAL(18,2) NULL, DiscAmt DECIMAL(18,2) NULL, TaxAmt DECIMAL(18,2) NULL, LineTotal DECIMAL(18,2) NULL,
                   PRIMARY KEY (DocKey, LineNum));
DECLARE @rcpt TABLE (RKey NVARCHAR(10) PRIMARY KEY, SeqNo INT, Number NVARCHAR(30) NULL, PayDate DATE, CustKey INT, Amount DECIMAL(18,2), Method NVARCHAR(20),
                     RefNo NVARCHAR(100) NULL, ChequeNo NVARCHAR(50) NULL, ChequeDate DATE NULL, Notes NVARCHAR(500) NULL, CreatedAt DATETIME, PaymentID INT NULL);
DECLARE @alloc TABLE (Ord INT PRIMARY KEY, SrcType CHAR(1), SrcKey NVARCHAR(10), InvKey NVARCHAR(10), Amount DECIMAL(18,2), AllocDate DATE);

/* loop / work variables */
DECLARE @i INT, @n INT, @un NVARCHAR(256), @rn NVARCHAR(256), @em NVARCHAR(256), @uid UNIQUEIDENTIFIER, @rid UNIQUEIDENTIFIER,
        @saltBin VARBINARY(16), @salt NVARCHAR(128), @hashBin VARBINARY(32), @hash NVARCHAR(128);
DECLARE @uOrgAdmin UNIQUEIDENTIFIER, @uHR UNIQUEIDENTIFIER, @uPrep UNIQUEIDENTIFIER, @uRev UNIQUEIDENTIFIER, @uAppr UNIQUEIDENTIFIER,
        @uAcct UNIQUEIDENTIFIER, @uAcct2 UNIQUEIDENTIFIER, @uAud UNIQUEIDENTIFIER, @uSales1 UNIQUEIDENTIFIER, @uSales2 UNIQUEIDENTIFIER;
DECLARE @eHR INT, @compLoan INT;
DECLARE @pName NVARCHAR(50), @periodId INT, @pStart DATE, @pEnd DATE, @tGen DATETIME, @tSubmit DATETIME, @tReview DATETIME, @tApprove DATETIME,
        @payDate DATE, @tPay DATETIME, @payRef NVARCHAR(100);
DECLARE @s INT, @prl INT, @eid INT, @hire DATE, @term DATE, @ecode NVARCHAR(50), @ename NVARCHAR(201), @pmethod NVARCHAR(20),
        @from DATE, @to DATE, @pDays INT, @wDays INT, @note NVARCHAR(100), @target VARCHAR(20), @payAmt DECIMAL(18,2), @reason NVARCHAR(500),
        @net DECIMAL(18,2), @amt DECIMAL(18,2), @tPayM DATETIME, @batch NVARCHAR(50), @ref NVARCHAR(50), @jno INT, @msg NVARCHAR(2048), @newStatus VARCHAR(20);
DECLARE @j INT, @jMax INT, @tid BIGINT, @invId INT;

BEGIN TRY
    BEGIN TRANSACTION;

    /* ============================================================ 1. users (one role each) */
    INSERT @users (UserName, RoleName, Email) VALUES
     (N'seed.orgadmin',    N'OrgAdmin',        N'farhana.rahman@example.com'),
     (N'seed.hr',          N'HR',              N'nusrat.jahan@example.com'),
     (N'seed.preparer',    N'PayrollPreparer', N'tanvir.ahmed@example.com'),
     (N'seed.reviewer',    N'PayrollReviewer', N'mahmudul.hasan@example.com'),
     (N'seed.approver',    N'PayrollApprover', N'sabrina.akter@example.com'),
     (N'seed.accountant',  N'Accountant',      N'rakib.hossain@example.com'),
     (N'seed.accountant2', N'Accountant',      N'shirin.sultana@example.com'),
     (N'seed.auditor',     N'Auditor',         N'kamrul.islam@example.com'),
     (N'seed.sales1',      N'User',            N'arif.chowdhury@example.com'),
     (N'seed.sales2',      N'User',            N'mitu.das@example.com');

    SELECT @i = 1, @n = COUNT(*) FROM @users;
    WHILE @i <= @n
    BEGIN
        SELECT @un = UserName, @rn = RoleName, @em = Email FROM @users WHERE Seq = @i;
        SET @uid = NULL;
        SELECT @uid = UserId FROM security.aspnet_Users WHERE LoweredUserName = LOWER(@un);
        IF @uid IS NOT NULL
            UPDATE @users SET UserId = @uid, Result = N'already existed - not changed' WHERE Seq = @i;
        ELSE
        BEGIN
            SET @uid = NEWID();
            -- same algorithm as AdminRepository.HashPassword: Base64(SHA256(UTF8(password + salt))), salt = Base64(16 random bytes)
            SET @saltBin = CRYPT_GEN_RANDOM(16);
            SET @salt = CAST(N'' AS XML).value('xs:base64Binary(sql:variable("@saltBin"))', 'NVARCHAR(128)');
            SET @hashBin = HASHBYTES('SHA2_256', CAST(@SeedPassword + @salt AS VARCHAR(400)));
            SET @hash = CAST(N'' AS XML).value('xs:base64Binary(sql:variable("@hashBin"))', 'NVARCHAR(128)');
            SELECT @rid = RoleId FROM security.aspnet_Roles WHERE LoweredRoleName = LOWER(@rn);

            INSERT security.aspnet_Users (ApplicationId, UserId, UserName, LoweredUserName, MobileAlias, IsAnonymous, LastActivityDate)
            VALUES (@App, @uid, @un, LOWER(@un), NULL, 0, GETUTCDATE());
            INSERT security.aspnet_Membership (ApplicationId, UserId, Password, PasswordFormat, PasswordSalt, Email, LoweredEmail, IsApproved, IsLockedOut,
                   CreateDate, LastLoginDate, LastPasswordChangedDate, LastLockoutDate, FailedPasswordAttemptCount, FailedPasswordAttemptWindowStart,
                   FailedPasswordAnswerAttemptCount, FailedPasswordAnswerAttemptWindowStart, Comment)
            VALUES (@App, @uid, @hash, 1, @salt, @em, LOWER(@em), 1, 0,
                   GETUTCDATE(), GETUTCDATE(), GETUTCDATE(), '1754-01-01T00:00:00', 0, '1754-01-01T00:00:00', 0, '1754-01-01T00:00:00', N'Test user (script 08)');
            INSERT security.aspnet_UsersInRoles (UserId, RoleId) VALUES (@uid, @rid);
            UPDATE @users SET UserId = @uid, Result = N'created' WHERE Seq = @i;
        END
        SET @i += 1;
    END

    SELECT @uOrgAdmin = UserId FROM @users WHERE UserName = N'seed.orgadmin';
    SELECT @uHR       = UserId FROM @users WHERE UserName = N'seed.hr';
    SELECT @uPrep     = UserId FROM @users WHERE UserName = N'seed.preparer';
    SELECT @uRev      = UserId FROM @users WHERE UserName = N'seed.reviewer';
    SELECT @uAppr     = UserId FROM @users WHERE UserName = N'seed.approver';
    SELECT @uAcct     = UserId FROM @users WHERE UserName = N'seed.accountant';
    SELECT @uAcct2    = UserId FROM @users WHERE UserName = N'seed.accountant2';
    SELECT @uAud      = UserId FROM @users WHERE UserName = N'seed.auditor';
    SELECT @uSales1   = UserId FROM @users WHERE UserName = N'seed.sales1';
    SELECT @uSales2   = UserId FROM @users WHERE UserName = N'seed.sales2';

    /* ============================================================ 2. HR master data */
    INSERT hr.Locations (LocationName, Address, City, Country) VALUES
     (N'Head Office',       N'House 52, Road 11, Banani', N'Dhaka',      N'Bangladesh'),
     (N'Chattogram Branch', N'45 Agrabad C/A',            N'Chattogram', N'Bangladesh');

    INSERT hr.Departments (DepartmentName, Description, IsActive, CreatedDate) VALUES
     (N'Management',             N'Board and executive management',              1, '2015-01-04T09:00:00'),
     (N'Finance & Accounts',     N'Accounting, payroll, treasury and audit',     1, '2015-01-04T09:00:00'),
     (N'Human Resources',        N'Recruitment, people operations and leave',    1, '2015-01-04T09:00:00'),
     (N'Sales & Marketing',      N'Corporate and distributor sales',             1, '2015-01-04T09:00:00'),
     (N'Operations',             N'Logistics, procurement and administration',   1, '2015-01-04T09:00:00'),
     (N'Information Technology', N'Internal systems and customer IT services',   1, '2015-01-04T09:00:00');

    INSERT hr.Designations (DesignationName, DepartmentID, IsActive)
    SELECT v.Name, d.DepartmentID, 1
    FROM (VALUES (N'Managing Director', N'Management'),
                 (N'Finance Manager', N'Finance & Accounts'), (N'Accountant', N'Finance & Accounts'),
                 (N'Payroll Officer', N'Finance & Accounts'), (N'Internal Auditor', N'Finance & Accounts'),
                 (N'HR Manager', N'Human Resources'), (N'HR Executive', N'Human Resources'),
                 (N'Sales Manager', N'Sales & Marketing'), (N'Sales Executive', N'Sales & Marketing'),
                 (N'Operations Manager', N'Operations'), (N'Operations Officer', N'Operations'),
                 (N'Software Engineer', N'Information Technology')) v(Name, Dept)
    JOIN hr.Departments d ON d.DepartmentName = v.Dept;

    INSERT @emp (No, Code, FirstName, LastName, Gender, DOB, Phone, Hire, Dept, Desig, Loc, SupNo, UserName, TermDate, TermReason,
                 PayMethod, BankName, Branch, AcctNo, Routing, Wallet, WalletNo, TIN) VALUES
     ( 1, N'EMP-0001', N'Farhana',  N'Rahman',    N'Female', '1978-04-12', N'01700-000001', '2015-01-04', N'Management',             N'Managing Director',  N'Head Office',       NULL, N'seed.orgadmin',    NULL, NULL,
          N'Bank', N'BRAC Bank PLC', N'Gulshan', N'1501100000001', N'060261726', NULL, NULL, N'501234560001'),
     ( 2, N'EMP-0002', N'Rakib',    N'Hossain',   N'Male',   '1984-09-03', N'01700-000002', '2017-03-01', N'Finance & Accounts',     N'Finance Manager',    N'Head Office',       1,    N'seed.accountant',  NULL, NULL,
          N'Bank', N'Dutch-Bangla Bank PLC', N'Motijheel', N'1051100000002', N'090274345', NULL, NULL, N'501234560002'),
     ( 3, N'EMP-0003', N'Shirin',   N'Sultana',   N'Female', '1992-01-22', N'01700-000003', '2020-07-01', N'Finance & Accounts',     N'Accountant',         N'Head Office',       2,    N'seed.accountant2', NULL, NULL,
          N'Bank', N'Dutch-Bangla Bank PLC', N'Gulshan', N'1051100000003', N'090261725', NULL, NULL, N'501234560003'),
     ( 4, N'EMP-0004', N'Tanvir',   N'Ahmed',     N'Male',   '1990-06-15', N'01700-000004', '2019-02-10', N'Finance & Accounts',     N'Payroll Officer',    N'Head Office',       2,    N'seed.preparer',    NULL, NULL,
          N'Bank', N'The City Bank PLC', N'Banani', N'2201000000004', N'225260434', NULL, NULL, N'501234560004'),
     ( 5, N'EMP-0005', N'Nusrat',   N'Jahan',     N'Female', '1986-11-30', N'01700-000005', '2016-05-15', N'Human Resources',        N'HR Manager',         N'Head Office',       1,    N'seed.hr',          NULL, NULL,
          N'Bank', N'Eastern Bank PLC', N'Gulshan', N'1011000000005', N'095261729', NULL, NULL, N'501234560005'),
     ( 6, N'EMP-0006', N'Mahmudul', N'Hasan',     N'Male',   '1994-02-08', N'01700-000006', '2021-09-01', N'Human Resources',        N'HR Executive',       N'Head Office',       5,    N'seed.reviewer',    NULL, NULL,
          N'MobileBanking', NULL, NULL, NULL, NULL, N'bKash', N'01700-000006', N'501234560006'),
     ( 7, N'EMP-0007', N'Sabrina',  N'Akter',     N'Female', '1983-08-19', N'01700-000007', '2016-10-01', N'Operations',             N'Operations Manager', N'Head Office',       1,    N'seed.approver',    NULL, NULL,
          N'Bank', N'BRAC Bank PLC', N'Banani', N'1501100000007', N'060260435', NULL, NULL, N'501234560007'),
     ( 8, N'EMP-0008', N'Arif',     N'Chowdhury', N'Male',   '1987-12-05', N'01700-000008', '2018-01-07', N'Sales & Marketing',      N'Sales Manager',      N'Head Office',       1,    N'seed.sales1',      NULL, NULL,
          N'Bank', N'The City Bank PLC', N'Gulshan', N'2201000000008', N'225261725', NULL, NULL, N'501234560008'),
     ( 9, N'EMP-0009', N'Mitu',     N'Das',       N'Female', '1996-03-27', N'01700-000009', '2022-04-03', N'Sales & Marketing',      N'Sales Executive',    N'Chattogram Branch', 8,    N'seed.sales2',      NULL, NULL,
          N'MobileBanking', NULL, NULL, NULL, NULL, N'Nagad', N'01700-000009', NULL),
     (10, N'EMP-0010', N'Kamrul',   N'Islam',     N'Male',   '1985-07-14', N'01700-000010', '2018-08-01', N'Finance & Accounts',     N'Internal Auditor',   N'Head Office',       1,    N'seed.auditor',     NULL, NULL,
          N'Bank', N'Eastern Bank PLC', N'Motijheel', N'1011000000010', N'095274342', NULL, NULL, N'501234560010'),
     (11, N'EMP-0011', N'Imran',    N'Kabir',     N'Male',   '1995-10-09', N'01700-000011', '2026-11-16', N'Information Technology', N'Software Engineer',  N'Head Office',       1,    NULL,                NULL, NULL,
          N'Bank', N'Dutch-Bangla Bank PLC', N'Banani', N'1051100000011', N'090260437', NULL, NULL, N'501234560011'),
     (12, N'EMP-0012', N'Sumaiya',  N'Islam',     N'Female', '1997-05-21', N'01700-000012', '2023-01-08', N'Operations',             N'Operations Officer', N'Chattogram Branch', 7,    NULL,                '2026-10-31', N'Resigned - higher studies abroad',
          N'Cash', NULL, NULL, NULL, NULL, NULL, NULL, NULL);

    INSERT hr.Employees (EmployeeCode, FirstName, LastName, Gender, DateOfBirth, Email, Phone, HireDate, DepartmentID, DesignationID, LocationID,
                         SupervisorID, UserId, IsActive, CreatedDate, TerminationDate, TerminationReason)
    SELECT e.Code, e.FirstName, e.LastName, e.Gender, e.DOB, LOWER(e.FirstName + N'.' + e.LastName) + N'@example.com', e.Phone, e.Hire,
           d.DepartmentID, g.DesignationID, l.LocationID, NULL, u.UserId, CASE WHEN e.TermDate IS NULL THEN 1 ELSE 0 END,
           CAST(e.Hire AS DATETIME), e.TermDate, e.TermReason
    FROM @emp e
    JOIN hr.Departments d ON d.DepartmentName = e.Dept
    JOIN hr.Designations g ON g.DesignationName = e.Desig AND g.DepartmentID = d.DepartmentID
    JOIN hr.Locations l ON l.LocationName = e.Loc
    LEFT JOIN @users u ON u.UserName = e.UserName
    ORDER BY e.No;

    UPDATE e SET EmployeeID = x.EmployeeID FROM @emp e JOIN hr.Employees x ON x.EmployeeCode = e.Code;
    IF EXISTS (SELECT 1 FROM @emp WHERE EmployeeID IS NULL)
    BEGIN
        ;THROW 50080, N'Not every seed employee could be created (department / designation / location lookup failed).', 1;
    END

    UPDATE x SET SupervisorID = s.EmployeeID
    FROM hr.Employees x JOIN @emp e ON e.EmployeeID = x.EmployeeID JOIN @emp s ON s.No = e.SupNo;

    SELECT @eHR = EmployeeID FROM @emp WHERE No = 5;

    INSERT hr.EmployeePaymentInfo (EmployeeID, PaymentMethod, BankName, BranchName, AccountName, AccountNumber, RoutingNumber,
                                   MobileWalletProvider, MobileWalletNumber, TaxIdentificationNo, UpdatedDate, UpdatedBy)
    SELECT e.EmployeeID, e.PayMethod, e.BankName, e.Branch, CASE WHEN e.PayMethod = N'Bank' THEN e.FirstName + N' ' + e.LastName END,
           e.AcctNo, e.Routing, e.Wallet, e.WalletNo, e.TIN, '2026-01-05T10:00:00', @uHR
    FROM @emp e;

    INSERT hr.Holidays (HolidayName, HolidayDate, Description) VALUES
     (N'Victory Day',                        '2026-12-16', N'National holiday'),
     (N'Christmas Day',                      '2026-12-25', N'Public holiday'),
     (N'International Mother Language Day',  '2027-02-21', N'National holiday'),
     (N'Independence Day',                   '2027-03-26', N'National holiday'),
     (N'Pohela Boishakh (Bangla New Year)',  '2027-04-14', N'Public holiday'),
     (N'May Day',                            '2027-05-01', N'Public holiday');

    /* leave types: re-use existing ones by name, add the missing ones */
    INSERT @lt (Name, MaxDays, IsPaid) VALUES (N'Annual Leave', 20, 1), (N'Sick Leave', 14, 1), (N'Casual Leave', 10, 1), (N'Unpaid Leave', 30, 0);
    UPDATE x SET LeaveTypeID = (SELECT TOP 1 t.LeaveTypeID FROM hr.LeaveTypes t WHERE t.LeaveTypeName = x.Name ORDER BY t.LeaveTypeID) FROM @lt x;
    INSERT hr.LeaveTypes (LeaveTypeName, MaxDaysPerYear, IsPaid) SELECT Name, MaxDays, IsPaid FROM @lt WHERE LeaveTypeID IS NULL;
    UPDATE x SET LeaveTypeID = (SELECT TOP 1 t.LeaveTypeID FROM hr.LeaveTypes t WHERE t.LeaveTypeName = x.Name ORDER BY t.LeaveTypeID) FROM @lt x;

    /* leave requests (none of them changes a seeded payroll: unpaid leave is only requested for January 2027) */
    INSERT hr.LeaveRequests (EmployeeID, LeaveTypeID, StartDate, EndDate, Reason, Status, ApprovedBy, RequestedDate, TotalDays, ApprovedOn, ApproverRemarks, ApprovedByUser)
    SELECT e.EmployeeID, t.LeaveTypeID, v.S, v.E, v.Reason, v.Status,
           CASE WHEN v.Status IN (N'Approved', N'Rejected') THEN @eHR END, v.Req, v.Days, v.Decided, v.Remarks,
           CASE WHEN v.Status IN (N'Approved', N'Rejected') THEN @uHR END
    FROM (VALUES
        (9,  N'Annual Leave', CAST('2026-11-10' AS DATE), CAST('2026-11-12' AS DATE), N'Family event in Sylhet', N'Approved',
             CAST('2026-11-02T10:15:00' AS DATETIME), CAST(3 AS DECIMAL(6,1)), CAST('2026-11-03T11:00:00' AS DATETIME), N'Approved - open orders handed over to Arif.'),
        (6,  N'Sick Leave',   '2026-12-03', '2026-12-03', N'Fever',                                   N'Approved', '2026-12-03T08:30:00', 1, '2026-12-03T09:45:00', N'Get well soon.'),
        (3,  N'Annual Leave', '2026-12-20', '2026-12-22', N'Personal travel',                         N'Rejected', '2026-12-01T12:00:00', 3, '2026-12-02T10:00:00', N'Year-end closing; please re-apply for January.'),
        (11, N'Casual Leave', '2026-12-14', '2026-12-15', N'House shifting',                          N'Pending',  '2026-12-08T16:20:00', 2, NULL, NULL),
        (4,  N'Unpaid Leave', '2027-01-11', '2027-01-13', N'Extended family visit (no paid leave left)', N'Pending', '2026-12-07T14:05:00', 3, NULL, NULL)
    ) v(EmpNo, LeaveType, S, E, Reason, Status, Req, Days, Decided, Remarks)
    JOIN @emp e ON e.No = v.EmpNo
    JOIN @lt t ON t.Name = v.LeaveType;

    /* attendance 1-8 Dec 2026 (Fri / Sat weekend); no absences, so the December draft payrolls stay valid */
    INSERT hr.Attendance (EmployeeID, AttendanceDate, CheckInTime, CheckOutTime, Status, Remarks, WorkHours, Source, UpdatedBy, UpdatedDate)
    SELECT e.EmployeeID, x.D,
           CASE WHEN st.Status = N'Leave' THEN NULL ELSE DATEADD(MINUTE, st.InMin, CAST(x.D AS DATETIME)) END,
           CASE WHEN st.Status = N'Leave' THEN NULL ELSE DATEADD(MINUTE, 18 * 60 + 5, CAST(x.D AS DATETIME)) END,
           st.Status,
           CASE st.Status WHEN N'Late' THEN N'Traffic congestion' WHEN N'Leave' THEN N'Approved sick leave' END,
           CASE WHEN st.Status = N'Leave' THEN NULL ELSE CAST(ROUND((18 * 60 + 5 - st.InMin) / 60.0, 2) AS DECIMAL(5,2)) END,
           N'Manual', @uHR, DATEADD(HOUR, 19, CAST(x.D AS DATETIME))
    FROM @emp e
    CROSS JOIN (VALUES (CAST('2026-12-01' AS DATE)), ('2026-12-02'), ('2026-12-03'), ('2026-12-06'), ('2026-12-07'), ('2026-12-08')) x(D)
    CROSS APPLY (SELECT CASE WHEN e.No = 6 AND x.D = '2026-12-03' THEN N'Leave'
                             WHEN (e.No + DAY(x.D)) % 5 = 0 THEN N'Late' ELSE N'Present' END AS Status,
                        CASE WHEN (e.No + DAY(x.D)) % 5 = 0 THEN 9 * 60 + 35 ELSE 8 * 60 + 55 END AS InMin) st
    WHERE e.TermDate IS NULL AND e.Hire <= x.D;

    /* recruitment */
    INSERT hr.JobPostings (Title, DepartmentID, Description, PostedDate, ExpiredDate, Status)
    SELECT v.Title, d.DepartmentID, v.Descr, v.Posted, v.Expires, v.Status
    FROM (VALUES
        (N'Senior Accountant', N'Finance & Accounts', N'CA (CC) / ACCA part-qualified, 4+ years in IFRS reporting and VAT.',
             CAST('2026-11-20T10:00:00' AS DATETIME), CAST('2026-12-31T23:59:00' AS DATETIME), N'Open'),
        (N'Sales Executive - Chattogram', N'Sales & Marketing', N'B2B sales of office furniture and IT services in the port area.',
             '2026-11-25T10:00:00', '2026-12-20T23:59:00', N'Open'),
        (N'Junior Software Engineer', N'Information Technology', N'.NET / SQL Server developer for internal systems.',
             '2026-09-01T10:00:00', '2026-09-30T23:59:00', N'Closed')
    ) v(Title, Dept, Descr, Posted, Expires, Status)
    JOIN hr.Departments d ON d.DepartmentName = v.Dept;

    INSERT hr.Applicants (JobID, ApplicantName, Email, Phone, ResumePath, Status)
    SELECT j.JobID, v.Name, v.Email, v.Phone, NULL, v.Status
    FROM (VALUES (N'Senior Accountant', N'Rashedul Karim', N'rashedul.karim@example.net', N'01800-000101', N'Shortlisted'),
                 (N'Senior Accountant', N'Farzana Yasmin', N'farzana.yasmin@example.net', N'01800-000102', N'Pending'),
                 (N'Sales Executive - Chattogram', N'Sajib Barua', N'sajib.barua@example.net', N'01800-000103', N'Reviewed'),
                 (N'Junior Software Engineer', N'Tahsin Ahmed', N'tahsin.ahmed@example.net', N'01800-000104', N'Rejected')
    ) v(Job, Name, Email, Phone, Status)
    JOIN hr.JobPostings j ON j.Title = v.Job;

    INSERT hr.Interviews (ApplicantID, ScheduledDate, InterviewerID, Remarks, Result)
    SELECT a.ApplicantID, v.At, e.EmployeeID, v.Remarks, v.Result
    FROM (VALUES (N'Rashedul Karim', CAST('2026-12-15T11:00:00' AS DATETIME), 2, N'Technical round: IFRS 15 / VAT returns', CAST(NULL AS NVARCHAR(20))),
                 (N'Tahsin Ahmed',   '2026-09-20T15:00:00',                   1, N'Panel interview',                         N'Failed')
    ) v(Applicant, At, EmpNo, Remarks, Result)
    JOIN hr.Applicants a ON a.ApplicantName = v.Applicant
    JOIN @emp e ON e.No = v.EmpNo;

    /* ============================================================ 3. payroll configuration */
    -- salary components: the active component with this name is re-used, a missing one is added (no account head:
    -- the posting setup accounts are used, as for the application's own system components)
    INSERT @comp (CKey, Name, ComponentType, IsFixed, IsTaxable) VALUES
     (N'BASIC',   N'Basic Salary',      'Earning',   1, 1),
     (N'HOUSE',   N'House Rent',        'Earning',   1, 0),
     (N'MEDICAL', N'Medical Allowance', 'Earning',   1, 0),
     (N'TAX',     N'Income Tax',        'Deduction', 1, 0);
    UPDATE x SET ComponentId = (SELECT TOP 1 c.ComponentId FROM payroll.SalaryComponents c
                                WHERE c.Name = x.Name AND c.ComponentType = x.ComponentType AND c.IsActive = 1 ORDER BY c.ComponentId) FROM @comp x;
    INSERT payroll.SalaryComponents (Name, ComponentType, IsFixed, IsTaxable, AccountHeadId, IsActive, CreatedDate, CreatedBy)
    SELECT Name, ComponentType, IsFixed, IsTaxable, NULL, 1, '2026-01-02T10:00:00', @uPrep FROM @comp WHERE ComponentId IS NULL;
    UPDATE x SET ComponentId = (SELECT TOP 1 c.ComponentId FROM payroll.SalaryComponents c
                                WHERE c.Name = x.Name AND c.ComponentType = x.ComponentType AND c.IsActive = 1 ORDER BY c.ComponentId) FROM @comp x;

    -- loan installment component exactly as PayrollService.GetOrCreateLoanComponentAsync chooses it
    SELECT TOP 1 @compLoan = ComponentId FROM payroll.SalaryComponents
    WHERE ComponentType = 'Deduction' AND IsActive = 1 AND Name LIKE N'%Loan%' ORDER BY Name;
    IF @compLoan IS NULL
    BEGIN
        INSERT payroll.SalaryComponents (Name, ComponentType, IsFixed, IsTaxable, AccountHeadId, IsActive, CreatedDate, CreatedBy)
        VALUES (N'Loan Installment', 'Deduction', 1, 0, NULL, 1, '2026-01-02T10:00:00', @uPrep);
        SET @compLoan = SCOPE_IDENTITY();
    END

    /* salary structures (BDT per month), revised on 1 Jan 2026; Shirin Sultana got a raise on 1 Oct 2026 */
    INSERT payroll.EmployeeSalaryStructures (EmployeeId, ComponentId, Amount, EffectiveFrom, EffectiveTo, IsActive, CreatedDate, CreatedBy)
    SELECT e.EmployeeID, c.ComponentId, v.Amount, v.F, v.T, 1, DATEADD(DAY, -3, CAST(v.F AS DATETIME)), @uHR
    FROM (
        SELECT s.EmpNo, x.CKey, x.Amount, CASE WHEN x.CKey = N'BASIC' THEN s.BasicFrom ELSE s.F END AS F, s.T
        FROM (VALUES
            ( 1, 150000, 75000, 10000, 18000, CAST('2026-01-01' AS DATE), CAST('2026-01-01' AS DATE), CAST(NULL AS DATE)),
            ( 2,  90000, 45000,  6000,  7500, '2026-01-01', '2026-01-01', NULL),
            ( 3,  45000, 22500,  3000,  1500, '2026-01-01', '2026-10-01', NULL),
            ( 4,  40000, 20000,  3000,  1200, '2026-01-01', '2026-01-01', NULL),
            ( 5,  80000, 40000,  5000,  6000, '2026-01-01', '2026-01-01', NULL),
            ( 6,  35000, 17500,  2500,   800, '2026-01-01', '2026-01-01', NULL),
            ( 7,  85000, 42500,  5000,  6500, '2026-01-01', '2026-01-01', NULL),
            ( 8,  75000, 37500,  5000,  5000, '2026-01-01', '2026-01-01', NULL),
            ( 9,  30000, 15000,  2500,     0, '2026-01-01', '2026-01-01', NULL),
            (10,  50000, 25000,  3000,  2000, '2026-01-01', '2026-01-01', NULL),
            (11,  60000, 30000,  4000,  3500, '2026-11-16', '2026-11-16', NULL),
            (12,  32000, 16000,  2500,     0, '2026-01-01', '2026-01-01', '2026-10-31')
        ) s(EmpNo, Basic, House, Medical, Tax, F, BasicFrom, T)
        CROSS APPLY (VALUES (N'BASIC', s.Basic), (N'HOUSE', s.House), (N'MEDICAL', s.Medical), (N'TAX', s.Tax)) x(CKey, Amount)
        WHERE x.Amount > 0
        UNION ALL
        SELECT 3, N'BASIC', 42000, '2026-01-01', '2026-09-30'      -- Shirin Sultana before the raise
    ) v
    JOIN @emp e ON e.No = v.EmpNo
    JOIN @comp c ON c.CKey = v.CKey;

    /* payroll periods and the processing calendar */
    INSERT @per (Name, StartDate, EndDate, CreatedOn, tGen, tSubmit, tReview, tApprove, PayDate, tPay, PayRef) VALUES
     (N'October 2026',  '2026-10-01', '2026-10-31', '2026-09-25T10:00:00', '2026-10-27T10:00:00', '2026-10-27T15:30:00', '2026-10-28T11:00:00',
                        '2026-10-29T16:00:00', '2026-11-02', '2026-11-02T11:00:00', N'Salary Oct-2026'),
     (N'November 2026', '2026-11-01', '2026-11-30', '2026-10-26T10:00:00', '2026-11-25T10:00:00', '2026-11-25T16:00:00', '2026-11-26T12:00:00',
                        '2026-11-27T15:00:00', '2026-12-01', '2026-12-01T11:00:00', N'Salary Nov-2026'),
     (N'December 2026', '2026-12-01', '2026-12-31', '2026-11-25T09:30:00', '2026-12-07T10:00:00', '2026-12-07T15:00:00', '2026-12-08T12:00:00',
                        NULL, NULL, NULL, NULL),
     (N'January 2027',  '2027-01-01', '2027-01-31', '2026-12-05T10:00:00', NULL, NULL, NULL, NULL, NULL, NULL, NULL);

    INSERT payroll.PayrollPeriods (Name, StartDate, EndDate, Status, IsLocked, CreatedBy, CreatedOn)
    SELECT Name, StartDate, EndDate, 'Draft', 0, @uPrep, CreatedOn FROM @per ORDER BY StartDate;
    UPDATE p SET PeriodId = x.PeriodId FROM @per p JOIN payroll.PayrollPeriods x ON x.Name = p.Name;

    /* ============================================================ 4. loans (requested by HR, decided by the payroll approver) */
    INSERT @loan (LKey, EmpNo, LoanType, Principal, Installment, StartDate, EndDate, Status, CreatedAt, DecidedAt, Reason) VALUES
     (1, 10, 'Loan',    60000,  5000, '2026-10-01', '2027-09-30', 'Active',   '2026-09-20T11:00:00', '2026-09-24T15:00:00', NULL),
     (2,  9, 'Advance', 20000, 10000, '2026-10-01', '2026-11-30', 'Active',   '2026-09-22T12:30:00', '2026-09-28T10:00:00', NULL),
     (3, 11, 'Advance', 15000,  5000, '2027-01-01', '2027-03-31', 'Pending',  '2026-12-05T14:00:00', NULL, NULL),
     (4,  4, 'Loan',   100000, 10000, '2026-12-01', '2027-09-30', 'Rejected', '2026-11-15T10:00:00', '2026-11-20T12:00:00',
          N'Requested amount exceeds two months'' basic salary (loan policy).');

    INSERT payroll.EmployeeLoans (EmployeeId, Type, PrincipalAmount, MonthlyInstallment, RemainingBalance, StartDate, EndDate, InterestRate, Status,
                                  ApprovedBy, ApprovedOn, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy, DisbursementTransactionId, DisbursedOn,
                                  PaymentAccountID, RejectionReason)
    SELECT e.EmployeeID, l.LoanType, l.Principal, l.Installment, l.Principal, l.StartDate, l.EndDate, 0, l.Status,
           CASE WHEN l.Status = 'Active' THEN @uAppr END, CASE WHEN l.Status = 'Active' THEN l.DecidedAt END,
           l.CreatedAt, @uHR, l.DecidedAt, CASE WHEN l.DecidedAt IS NOT NULL THEN @uAppr END, NULL,
           CASE WHEN l.Status = 'Active' THEN CAST(l.DecidedAt AS DATE) END, CASE WHEN l.Status = 'Active' THEN @aPayAcct END,
           l.Reason
    FROM @loan l JOIN @emp e ON e.No = l.EmpNo
    ORDER BY l.LKey;
    UPDATE l SET LoanId = x.LoanId
    FROM @loan l JOIN @emp e ON e.No = l.EmpNo
    JOIN payroll.EmployeeLoans x ON x.EmployeeId = e.EmployeeID AND x.Type = l.LoanType AND x.StartDate = l.StartDate;

    /* disbursement of the approved loans: journal LOAN-{id} (Dr employee loans / Cr payment account) + ledger row */
    SELECT @i = MIN(LKey) FROM @loan WHERE Status = 'Active';
    WHILE @i IS NOT NULL
    BEGIN
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
        SELECT CAST(l.DecidedAt AS DATE), N'LOAN-' + CAST(l.LoanId AS NVARCHAR(10)),
               LEFT(l.LoanType + N' disbursed to ' + e.Code + N' ' + e.FirstName + N' ' + e.LastName, 255), N'Posted', @uAppr, l.DecidedAt
        FROM @loan l JOIN @emp e ON e.No = l.EmpNo WHERE l.LKey = @i;
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit)
        SELECT @jno, @aEmpLoan, Principal, 0 FROM @loan WHERE LKey = @i
        UNION ALL SELECT @jno, @aPayAcct, 0, Principal FROM @loan WHERE LKey = @i;
        INSERT @jref (JNo, RefTable, RefId) SELECT @jno, N'payroll.EmployeeLoans', LoanId FROM @loan WHERE LKey = @i;

        INSERT payroll.LoanTransactions (LoanId, PayrollId, TransactionType, Amount, TransactionDate, BalanceAfter, AccountingTransactionId, Remarks, CreatedDate, CreatedBy)
        SELECT LoanId, NULL, N'Disbursement', Principal, CAST(DecidedAt AS DATE), Principal, NULL, N'Loan disbursed', DecidedAt, @uAppr FROM @loan WHERE LKey = @i;
        INSERT @jref (JNo, RefTable, RefId) VALUES (@jno, N'payroll.LoanTransactions', SCOPE_IDENTITY());

        SELECT @i = MIN(LKey) FROM @loan WHERE Status = 'Active' AND LKey > @i;
    END

    /* ============================================================ 5. payrolls (generate -> submit -> review -> approve -> pay) */
    INSERT @plan (PeriodName, EmpNo, Target, PayAmount, Reason)
    SELECT N'October 2026', v.n, 'Paid', NULL, NULL FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(12)) v(n);
    INSERT @plan (PeriodName, EmpNo, Target, PayAmount, Reason) VALUES
     (N'November 2026', 1, 'Paid', NULL, NULL), (N'November 2026', 2, 'Paid', NULL, NULL), (N'November 2026', 3, 'Paid', NULL, NULL),
     (N'November 2026', 4, 'Paid', NULL, NULL), (N'November 2026', 5, 'Paid', NULL, NULL), (N'November 2026', 6, 'Paid', NULL, NULL),
     (N'November 2026', 7, 'Approved', NULL, NULL), (N'November 2026', 8, 'PartiallyPaid', 50000, NULL),
     (N'November 2026', 9, 'Paid', NULL, NULL), (N'November 2026', 10, 'Paid', NULL, NULL), (N'November 2026', 11, 'Approved', NULL, NULL),
     (N'December 2026', 1, 'Draft', NULL, NULL), (N'December 2026', 2, 'Draft', NULL, NULL), (N'December 2026', 3, 'Draft', NULL, NULL),
     (N'December 2026', 4, 'PendingReview', NULL, NULL), (N'December 2026', 5, 'PendingReview', NULL, NULL), (N'December 2026', 6, 'PendingReview', NULL, NULL),
     (N'December 2026', 7, 'PendingApproval', NULL, NULL), (N'December 2026', 8, 'PendingApproval', NULL, NULL), (N'December 2026', 9, 'PendingApproval', NULL, NULL),
     (N'December 2026', 10, 'Rejected', NULL, N'Income tax deduction does not match the revised tax certificate; please re-check before submitting.'),
     (N'December 2026', 11, 'Draft', NULL, NULL);

    SELECT @pName = MIN(Name) FROM @per WHERE StartDate = (SELECT MIN(p.StartDate) FROM @per p WHERE p.tGen IS NOT NULL);
    WHILE @pName IS NOT NULL
    BEGIN
        SELECT @periodId = PeriodId, @pStart = StartDate, @pEnd = EndDate, @tGen = tGen, @tSubmit = tSubmit, @tReview = tReview,
               @tApprove = tApprove, @payDate = PayDate, @tPay = tPay, @payRef = PayRef
        FROM @per WHERE Name = @pName;
        SET @pDays = DATEDIFF(DAY, @pStart, @pEnd) + 1;

        /* ---- 5a. generate (PayrollService.GeneratePayrollForEmployeeAsync) */
        SELECT @s = MIN(Seq) FROM @plan WHERE PeriodName = @pName;
        WHILE @s IS NOT NULL
        BEGIN
            SELECT @eid = e.EmployeeID, @hire = e.Hire, @term = e.TermDate, @ecode = e.Code
            FROM @plan p JOIN @emp e ON e.No = p.EmpNo WHERE p.Seq = @s;

            SET @from = CASE WHEN @hire > @pStart THEN @hire ELSE @pStart END;
            SET @to   = CASE WHEN @term IS NOT NULL AND @term < @pEnd THEN @term ELSE @pEnd END;
            IF @to < @from
            BEGIN
                SET @msg = @ecode + N' is not employed in ' + @pName + N'.';
                THROW 50081, @msg, 1;
            END
            SET @wDays = DATEDIFF(DAY, @from, @to) + 1;
            SET @note = CASE WHEN @wDays < @pDays THEN N'Prorated ' + CAST(@wDays AS NVARCHAR(10)) + N'/' + CAST(@pDays AS NVARCHAR(10)) + N' days' END;

            IF NOT EXISTS (SELECT 1 FROM payroll.EmployeeSalaryStructures s WHERE s.EmployeeId = @eid AND s.IsActive = 1
                           AND s.EffectiveFrom <= @to AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @to))
               OR EXISTS (SELECT s.ComponentId FROM payroll.EmployeeSalaryStructures s WHERE s.EmployeeId = @eid AND s.IsActive = 1
                          AND s.EffectiveFrom <= @to AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @to) GROUP BY s.ComponentId HAVING COUNT(*) > 1)
            BEGIN
                SET @msg = @ecode + N': no unique salary structure effective on ' + CONVERT(NVARCHAR(10), @to, 120) + N'.';
                THROW 50082, @msg, 1;
            END

            INSERT payroll.Payrolls (PeriodId, EmployeeId, GrossSalary, TotalDeduction, NetSalary, Status, GeneratedOn, CreatedDate, CreatedBy, PaidAmount)
            VALUES (@periodId, @eid, 0, 0, 0, 'Draft', @tGen, @tGen, @uPrep, 0);
            SET @prl = SCOPE_IDENTITY();

            INSERT payroll.PayrollDetails (PayrollId, ComponentId, ComponentType, Amount, IsManual, Reference, CreatedDate, CreatedBy)
            SELECT @prl, s.ComponentId, c.ComponentType, x.Amt, 0, @note, @tGen, @uPrep
            FROM payroll.EmployeeSalaryStructures s
            JOIN payroll.SalaryComponents c ON c.ComponentId = s.ComponentId
            CROSS APPLY (SELECT CAST(CASE WHEN @wDays >= @pDays THEN ROUND(s.Amount, 2)
                                          ELSE ROUND(s.Amount * @wDays / @pDays, 2) END AS DECIMAL(18,2)) AS Amt) x
            WHERE s.EmployeeId = @eid AND s.IsActive = 1 AND s.EffectiveFrom <= @to AND (s.EffectiveTo IS NULL OR s.EffectiveTo >= @to) AND x.Amt <> 0
            ORDER BY s.Id;

            -- installments of active loans (the balance is reduced only when the payroll is approved)
            INSERT payroll.PayrollDetails (PayrollId, ComponentId, ComponentType, Amount, IsManual, Reference, CreatedDate, CreatedBy)
            SELECT @prl, @compLoan, 'Deduction', CASE WHEN l.MonthlyInstallment < l.RemainingBalance THEN l.MonthlyInstallment ELSE l.RemainingBalance END,
                   0, N'Loan-' + CAST(l.LoanId AS NVARCHAR(10)), @tGen, @uPrep
            FROM payroll.EmployeeLoans l
            WHERE l.EmployeeId = @eid AND l.Status = 'Active' AND l.RemainingBalance > 0 AND l.StartDate <= @pEnd
            ORDER BY l.StartDate;

            UPDATE p SET GrossSalary = x.G, TotalDeduction = x.D, NetSalary = x.G - x.D
            FROM payroll.Payrolls p
            CROSS APPLY (SELECT ISNULL(SUM(CASE WHEN d.ComponentType = 'Earning' THEN d.Amount END), 0) AS G,
                                ISNULL(SUM(CASE WHEN d.ComponentType = 'Deduction' THEN d.Amount END), 0) AS D
                         FROM payroll.PayrollDetails d WHERE d.PayrollId = p.PayrollId) x
            WHERE p.PayrollId = @prl;
            IF (SELECT NetSalary FROM payroll.Payrolls WHERE PayrollId = @prl) < 0
            BEGIN
                SET @msg = @ecode + N': deductions exceed the gross salary.';
                THROW 50083, @msg, 1;
            END

            UPDATE @plan SET PayrollId = @prl WHERE Seq = @s;
            SELECT @s = MIN(Seq) FROM @plan WHERE PeriodName = @pName AND Seq > @s;
        END

        UPDATE payroll.PayrollPeriods SET Status = 'Generated', UpdatedDate = @tGen, UpdatedBy = @uPrep WHERE PeriodId = @periodId;

        /* ---- 5b. workflow */
        SELECT @s = MIN(Seq) FROM @plan WHERE PeriodName = @pName;
        WHILE @s IS NOT NULL
        BEGIN
            SELECT @prl = p.PayrollId, @target = p.Target, @payAmt = p.PayAmount, @reason = p.Reason,
                   @eid = e.EmployeeID, @ecode = e.Code, @ename = e.FirstName + N' ' + e.LastName, @pmethod = e.PayMethod
            FROM @plan p JOIN @emp e ON e.No = p.EmpNo WHERE p.Seq = @s;

            IF @target <> 'Draft'                      -- submitted by the preparer
            BEGIN
                UPDATE payroll.Payrolls SET Status = 'PendingReview', SubmittedBy = @uPrep, SubmittedOn = @tSubmit, UpdatedDate = @tSubmit, UpdatedBy = @uPrep
                WHERE PayrollId = @prl;
                INSERT payroll.PayrollAuditTrail (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
                VALUES (@prl, 'PendingReview', 'Draft', 'PendingReview', @uPrep, @tSubmit, N'Submitted for review');
            END

            IF @target = 'Rejected'                    -- rejected by the reviewer
            BEGIN
                UPDATE payroll.Payrolls SET Status = 'Rejected', RejectedBy = @uRev, RejectedOn = @tReview, RejectionReason = @reason,
                       UpdatedDate = @tReview, UpdatedBy = @uRev
                WHERE PayrollId = @prl;
                INSERT payroll.PayrollAuditTrail (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
                VALUES (@prl, 'Rejected', 'PendingReview', 'Rejected', @uRev, @tReview, @reason);
            END

            IF @target IN ('PendingApproval', 'Approved', 'PartiallyPaid', 'Paid')   -- reviewed
            BEGIN
                UPDATE payroll.Payrolls SET Status = 'PendingApproval', ReviewedBy = @uRev, ReviewedOn = @tReview, UpdatedDate = @tReview, UpdatedBy = @uRev
                WHERE PayrollId = @prl;
                INSERT payroll.PayrollAuditTrail (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
                VALUES (@prl, 'PendingApproval', 'PendingReview', 'PendingApproval', @uRev, @tReview, N'Reviewed');
            END

            IF @target IN ('Approved', 'PartiallyPaid', 'Paid')   -- approved: accrual journal + loan installments
            BEGIN
                SET @ref = N'PAY-' + CAST(@periodId AS NVARCHAR(10)) + N'-' + CAST(@eid AS NVARCHAR(10));
                INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
                VALUES (@pEnd, @ref, LEFT(N'Payroll ' + @pName + N' - ' + @ecode + N' ' + @ename, 255), N'Posted', @uAppr, @tApprove);
                SET @jno = (SELECT MAX(JNo) FROM @jh);

                -- PayrollService.BuildPayrollAccrualJournalAsync: earnings Dr (component head account when it has exactly one
                -- active account, else salary expense); loan installments Cr employee loans; other deductions Cr (head account
                -- or deduction payable); net Cr salary payable
                INSERT @jd (JNo, AccountID, Debit, Credit)
                SELECT @jno, x.AccountID, SUM(x.Dr), SUM(x.Cr)
                FROM (
                    SELECT CASE WHEN d.ComponentType = 'Earning' THEN ISNULL(h.HeadAccount, @aSalExp)
                                WHEN d.Reference LIKE N'Loan-%' THEN @aEmpLoan
                                ELSE ISNULL(h.HeadAccount, @aDedPay) END AS AccountID,
                           CASE WHEN d.ComponentType = 'Earning' THEN d.Amount ELSE 0 END AS Dr,
                           CASE WHEN d.ComponentType = 'Deduction' THEN d.Amount ELSE 0 END AS Cr
                    FROM payroll.PayrollDetails d
                    JOIN payroll.SalaryComponents c ON c.ComponentId = d.ComponentId
                    OUTER APPLY (SELECT CASE WHEN COUNT(*) = 1 THEN MIN(a.AccountID) END AS HeadAccount
                                 FROM Account.Accounts a WHERE a.HeadID = c.AccountHeadId AND a.IsActive = 1 AND a.IsDeleted = 0) h
                    WHERE d.PayrollId = @prl AND d.Amount <> 0
                    UNION ALL
                    SELECT @aSalPay, 0, p.NetSalary FROM payroll.Payrolls p WHERE p.PayrollId = @prl AND p.NetSalary <> 0
                ) x
                GROUP BY x.AccountID, CASE WHEN x.Cr > 0 THEN 'C' ELSE 'D' END;
                INSERT @jref (JNo, RefTable, RefId) VALUES (@jno, N'payroll.Payrolls', @prl);

                IF EXISTS (SELECT 1 FROM payroll.PayrollDetails d
                           LEFT JOIN payroll.EmployeeLoans l ON l.LoanId = TRY_CAST(REPLACE(d.Reference, N'Loan-', N'') AS INT) AND l.Status = 'Active'
                           WHERE d.PayrollId = @prl AND d.ComponentType = 'Deduction' AND d.Reference LIKE N'Loan-%' AND l.LoanId IS NULL)
                BEGIN
                    SET @msg = @ecode + N': a loan of this payroll is no longer active.';
                    THROW 50084, @msg, 1;
                END

                DELETE @newIds;
                INSERT payroll.LoanTransactions (LoanId, PayrollId, TransactionType, Amount, TransactionDate, BalanceAfter, AccountingTransactionId, Remarks, CreatedDate, CreatedBy)
                OUTPUT inserted.LoanTransactionID INTO @newIds (Id)
                SELECT l.LoanId, @prl, N'Installment', x.Amt, @pEnd, l.RemainingBalance - x.Amt, NULL, LEFT(N'Payroll ' + @ref, 300), @tApprove, @uAppr
                FROM (SELECT TRY_CAST(REPLACE(d.Reference, N'Loan-', N'') AS INT) AS LoanId, SUM(d.Amount) AS Amt
                      FROM payroll.PayrollDetails d
                      WHERE d.PayrollId = @prl AND d.ComponentType = 'Deduction' AND d.Reference LIKE N'Loan-%'
                      GROUP BY TRY_CAST(REPLACE(d.Reference, N'Loan-', N'') AS INT)) r
                JOIN payroll.EmployeeLoans l ON l.LoanId = r.LoanId AND l.Status = 'Active'
                CROSS APPLY (SELECT CASE WHEN r.Amt < l.RemainingBalance THEN r.Amt ELSE l.RemainingBalance END AS Amt) x
                WHERE x.Amt > 0;
                INSERT @jref (JNo, RefTable, RefId) SELECT @jno, N'payroll.LoanTransactions', Id FROM @newIds;

                UPDATE l SET RemainingBalance = t.BalanceAfter,
                             Status = CASE WHEN t.BalanceAfter <= 0 THEN 'Closed' ELSE l.Status END,
                             UpdatedDate = @tApprove, UpdatedBy = @uAppr
                FROM payroll.EmployeeLoans l
                JOIN payroll.LoanTransactions t ON t.LoanId = l.LoanId AND t.PayrollId = @prl AND t.TransactionType = N'Installment';

                UPDATE payroll.Payrolls SET Status = 'Approved', ApprovedBy = @uAppr, ApprovedOn = @tApprove, UpdatedDate = @tApprove, UpdatedBy = @uAppr
                WHERE PayrollId = @prl;
                INSERT payroll.PayrollAuditTrail (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
                VALUES (@prl, 'Approved', 'PendingApproval', 'Approved', @uAppr, @tApprove, N'Payroll approved and posted (' + @ref + N')');
            END

            IF @target IN ('PartiallyPaid', 'Paid')   -- paid by the accountant: Dr salary payable / Cr payment account
            BEGIN
                SELECT @net = NetSalary FROM payroll.Payrolls WHERE PayrollId = @prl;
                SET @amt = CASE WHEN @target = 'Paid' THEN @net ELSE @payAmt END;
                IF @amt IS NULL OR @amt <= 0 OR @amt > @net OR (@target = 'PartiallyPaid' AND @amt >= @net)
                BEGIN
                    SET @msg = @ecode + N': invalid seed payment amount.';
                    THROW 50085, @msg, 1;
                END
                SET @tPayM = DATEADD(MINUTE, CASE @pmethod WHEN N'Bank' THEN 0 WHEN N'MobileBanking' THEN 5 ELSE 10 END, @tPay);
                SET @batch = N'BATCH-' + REPLACE(REPLACE(REPLACE(CONVERT(VARCHAR(19), @tPayM, 120), '-', ''), ':', ''), ' ', '');
                SET @ref = N'SALPAY-' + CAST(@prl AS NVARCHAR(10)) + N'-1';
                SET @newStatus = CASE WHEN @amt >= @net THEN 'Paid' ELSE 'PartiallyPaid' END;

                INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
                VALUES (@payDate, @ref, LEFT(LTRIM(RTRIM(N'Salary payment ' + @ecode + N' ' + @ename + N' (' + @pmethod + N' ' + @payRef + N')')), 255),
                        N'Posted', @uAcct, @tPayM);
                SET @jno = (SELECT MAX(JNo) FROM @jh);
                INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aSalPay, @amt, 0), (@jno, @aPayAcct, 0, @amt);

                INSERT payroll.SalaryPayments (PayrollId, PaymentMethod, PaymentDate, PaymentReference, Amount, Status, TransactionId, ApprovedBy, ApprovedOn,
                                               CreatedDate, CreatedBy, PaymentAccountID, BatchReference)
                VALUES (@prl, @pmethod, @payDate, @payRef, @amt, 'Paid', NULL, @uAcct, @tPayM, @tPayM, @uAcct, @aPayAcct, @batch);
                INSERT @jref (JNo, RefTable, RefId) VALUES (@jno, N'payroll.SalaryPayments', SCOPE_IDENTITY());

                UPDATE payroll.Payrolls SET PaidAmount = @amt, Status = @newStatus, UpdatedDate = @tPayM, UpdatedBy = @uAcct WHERE PayrollId = @prl;
                INSERT payroll.PayrollAuditTrail (PayrollId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Remarks)
                VALUES (@prl, @newStatus, 'Approved', @newStatus, @uAcct, @tPayM, N'Paid ' + FORMAT(@amt, 'N2', 'en-US') + N' via ' + @pmethod + N' ref ' + @payRef);
            END

            SELECT @s = MIN(Seq) FROM @plan WHERE PeriodName = @pName AND Seq > @s;
        END

        /* ---- 5c. period becomes Paid when every payroll is paid (PayrollRepository.RefreshPeriodPaidStatusAsync) */
        IF NOT EXISTS (SELECT 1 FROM payroll.Payrolls WHERE PeriodId = @periodId AND Status <> 'Paid')
            UPDATE payroll.PayrollPeriods SET Status = 'Paid', UpdatedDate = @tPay, UpdatedBy = @uAcct WHERE PeriodId = @periodId;

        SELECT @pName = (SELECT TOP 1 Name FROM @per WHERE tGen IS NOT NULL AND StartDate > @pStart ORDER BY StartDate);
    END

    /* ============================================================ 6. manual journals (maker-checker: every journal has a creator) */
    IF @aEquity IS NOT NULL
    BEGIN
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate)
        VALUES ('2026-09-01', N'JV-2026-0001', N'Capital introduced by the owners (bank deposit)', N'Approved', @uAcct, '2026-09-01T10:00:00', @uOrgAdmin, '2026-09-01T15:00:00');
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aPayAcct, 5000000, 0), (@jno, @aEquity, 0, 5000000);
    END
    ELSE
        PRINT N'Note: no active Equity account - the capital journal JV-2026-0001 was not created.';

    IF @aOfficeExp IS NOT NULL
    BEGIN
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate) VALUES
         ('2026-10-05', N'JV-2026-0002', N'Office rent - October 2026 (Banani head office)',  N'Approved',        @uAcct2, '2026-10-05T11:00:00', @uAcct,     '2026-10-06T10:30:00');
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aOfficeExp, 120000, 0), (@jno, @aPayAcct, 0, 120000);

        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate) VALUES
         ('2026-11-05', N'JV-2026-0003', N'Office rent - November 2026 (Banani head office)', N'Approved',        @uAcct2, '2026-11-05T11:00:00', @uOrgAdmin, '2026-11-05T17:00:00');
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aOfficeExp, 120000, 0), (@jno, @aPayAcct, 0, 120000);

        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate) VALUES
         ('2026-11-20', N'JV-2026-0004', N'Office rent - November 2026 | Rejected: Duplicate of JV-2026-0003', N'Rejected', @uAcct2, '2026-11-20T10:00:00', @uAcct, '2026-11-20T14:00:00');
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aOfficeExp, 120000, 0), (@jno, @aPayAcct, 0, 120000);

        -- submitted by its maker: another accountant, OrgAdmin or SuperAdmin must approve it
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate) VALUES
         ('2026-12-05', N'JV-2026-0005', N'Office rent - December 2026 (Banani head office)', N'PendingApproval', @uAcct2, '2026-12-05T11:00:00', @uAcct2,    '2026-12-05T11:05:00');
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aOfficeExp, 120000, 0), (@jno, @aPayAcct, 0, 120000);

        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate) VALUES
         ('2026-12-08', N'JV-2026-0006', N'Office rent advance - January 2027',               N'Draft',           @uAcct,  '2026-12-08T16:00:00', NULL,       NULL);
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit) VALUES (@jno, @aOfficeExp, 120000, 0), (@jno, @aPayAcct, 0, 120000);
    END
    ELSE
        PRINT N'Note: no active Expense account outside the posting setup - the office rent journals JV-2026-0002..0006 were not created.';

    /* ============================================================ 7. sales */
    /* numbering exactly like SalesRepository.NextNumberAsync (prefix + zero padded number); missing rows get the script 03 defaults */
    INSERT sales.DocumentSequences (DocumentType, Prefix, NextNumber, PadLength)
    SELECT v.DocumentType, v.Prefix, 1, v.PadLength
    FROM (VALUES (N'Customer', N'CUS-', 5), (N'Product', N'PRD-', 5), (N'Quotation', N'QT-', 6), (N'SalesOrder', N'SO-', 6),
                 (N'Delivery', N'DN-', 6), (N'Invoice', N'INV-', 6), (N'Payment', N'RCPT-', 6), (N'SalesReturn', N'CN-', 6)) v(DocumentType, Prefix, PadLength)
    WHERE NOT EXISTS (SELECT 1 FROM sales.DocumentSequences d WHERE d.DocumentType = v.DocumentType);
    INSERT @seq (DocumentType, Prefix, PadLength, Used)
    SELECT DocumentType, Prefix, PadLength, 0 FROM sales.DocumentSequences
    WHERE DocumentType IN (N'Customer', N'Product', N'Quotation', N'SalesOrder', N'Delivery', N'Invoice', N'Payment', N'SalesReturn');

    INSERT sales.CustomerGroups (GroupName, Description, DefaultDiscountPercent, DefaultPaymentTermDays, IsActive, CreatedDate, CreatedBy) VALUES
     (N'Corporate',   N'Companies with a framework agreement', 5,  30, 1, '2026-01-10T10:00:00', @uAcct),
     (N'Retail',      N'Walk-in and small business customers', 0,   0, 1, '2026-01-10T10:00:00', @uAcct),
     (N'Distributor', N'Regional resellers',                   10, 45, 1, '2026-01-10T10:00:00', @uAcct);

    INSERT @sp (EmpNo, Pct, Target) VALUES (8, 2, 1500000), (9, 3, 800000);
    INSERT sales.Salespersons (EmployeeID, CommissionPercent, MonthlyTarget, IsActive, CreatedDate, CreatedBy)
    SELECT e.EmployeeID, s.Pct, s.Target, 1, '2026-01-10T10:30:00', @uAcct FROM @sp s JOIN @emp e ON e.No = s.EmpNo;
    UPDATE s SET SalespersonID = x.SalespersonID FROM @sp s JOIN @emp e ON e.No = s.EmpNo JOIN sales.Salespersons x ON x.EmployeeID = e.EmployeeID;

    INSERT @prod (PKey, Name, Description, ProductType, UoM, Price, TaxPct) VALUES
     (1, N'Executive Office Desk',          N'1.8 m engineered wood desk with cable tray',      N'Goods',   N'Pcs',  18500, 15),
     (2, N'Ergonomic Office Chair',         N'Mesh back, adjustable lumbar support',            N'Goods',   N'Pcs',   9500, 15),
     (3, N'A4 Copy Paper 80gsm',            N'500 sheets per ream',                             N'Goods',   N'Ream',   450,  5),
     (4, N'Laser Printer Toner Cartridge',  N'Compatible black toner, 2,600 pages',             N'Goods',   N'Pcs',   6200, 15),
     (5, N'On-site IT Support',             N'Network / workstation support, per hour',         N'Service', N'Hour',  2500, 15),
     (6, N'Office Setup and Installation',  N'Furniture assembly and workstation installation', N'Service', N'Job',  15000, 15);
    UPDATE p SET Code = q.Prefix + CASE WHEN LEN(CAST(p.PKey AS NVARCHAR(20))) >= q.PadLength THEN CAST(p.PKey AS NVARCHAR(20))
                                        ELSE RIGHT(REPLICATE(N'0', q.PadLength) + CAST(p.PKey AS NVARCHAR(20)), q.PadLength) END
    FROM @prod p CROSS JOIN (SELECT Prefix, PadLength FROM @seq WHERE DocumentType = N'Product') q;
    INSERT sales.Products (ProductCode, ProductName, Description, ProductType, UnitOfMeasure, UnitPrice, TaxPercent, RevenueAccountID, IsActive, IsDeleted, CreatedDate, CreatedBy)
    SELECT Code, Name, Description, ProductType, UoM, Price, TaxPct, NULL, 1, 0, '2026-01-12T10:00:00', @uAcct FROM @prod ORDER BY PKey;
    UPDATE p SET ProductID = x.ProductID FROM @prod p JOIN sales.Products x ON x.ProductCode = p.Code;
    UPDATE @seq SET Used = (SELECT COUNT(*) FROM @prod) WHERE DocumentType = N'Product';

    INSERT @cust (CKey, Name, GroupName, Contact, Email, Phone, Mobile, TaxNo, CreditLimit, Terms, SPNo, Notes, BillLine, BillCity, BillPost, ShipLine, ShipCity, ShipPost) VALUES
     (1, N'Meghna Textiles Ltd.',       N'Corporate',   N'Habibur Rahman',   N'procurement@meghna-textiles.example', N'02-55000101', N'01711-000101', N'000000001-0101', 1000000, 30, 8,
         N'Key account - head office procurement', N'House 12, Road 45, Gulshan-2', N'Dhaka', N'1212', N'Plot 21, BSCIC Industrial Area', N'Narayanganj', N'1400'),
     (2, N'Padma Pharmaceuticals Ltd.', N'Corporate',   N'Dr. Selina Haque', N'admin@padma-pharma.example',          N'02-55000102', N'01711-000102', N'000000001-0102', 1500000, 30, 8,
         N'IT services framework agreement 2027 under negotiation', N'210 Tejgaon Industrial Area', N'Dhaka', N'1208', NULL, NULL, NULL),
     (3, N'Karnaphuli Traders',         N'Distributor', N'Jashim Uddin',     N'orders@karnaphuli-traders.example',   N'031-7100103', N'01811-000103', N'000000001-0103',  800000, 45, 9,
         N'Distributor for stationery in Chattogram', N'78 Agrabad C/A', N'Chattogram', N'4100', N'Warehouse 4, Sagorika Road, Pahartali', N'Chattogram', N'4202'),
     (4, N'Green Leaf Restaurant',      N'Retail',      N'Rafiq Ahmed',      N'manager@greenleaf.example',           N'02-55000104', N'01911-000104', NULL,              100000,  7, 9,
         NULL, N'15 Road 27, Dhanmondi', N'Dhaka', N'1209', NULL, NULL, NULL),
     (5, N'Sundarban Logistics Ltd.',   N'Corporate',   N'Tahmina Akhter',   N'finance@sundarban-logistics.example', N'02-55000105', N'01711-000105', N'000000001-0105',  500000, 30, 8,
         NULL, N'9 Kawran Bazar', N'Dhaka', N'1215', NULL, NULL, NULL);
    UPDATE c SET Code = q.Prefix + CASE WHEN LEN(CAST(c.CKey AS NVARCHAR(20))) >= q.PadLength THEN CAST(c.CKey AS NVARCHAR(20))
                                        ELSE RIGHT(REPLICATE(N'0', q.PadLength) + CAST(c.CKey AS NVARCHAR(20)), q.PadLength) END
    FROM @cust c CROSS JOIN (SELECT Prefix, PadLength FROM @seq WHERE DocumentType = N'Customer') q;
    INSERT sales.Customers (CustomerCode, CustomerName, CustomerGroupID, ContactPerson, Email, Phone, Mobile, TaxNumber, CreditLimit, PaymentTermDays,
                            OpeningBalance, OpeningBalanceDate, ReceivableAccountID, SalespersonID, OrganizationID, Notes, IsActive, IsDeleted, CreatedDate, CreatedBy)
    SELECT c.Code, c.Name, g.CustomerGroupID, c.Contact, c.Email, c.Phone, c.Mobile, c.TaxNo, c.CreditLimit, c.Terms,
           0, NULL, NULL, s.SalespersonID, @Org, c.Notes, 1, 0, DATEADD(DAY, c.CKey, CAST('2026-01-15T10:00:00' AS DATETIME)),
           CASE WHEN c.SPNo = 9 THEN @uSales2 ELSE @uSales1 END
    FROM @cust c JOIN sales.CustomerGroups g ON g.GroupName = c.GroupName LEFT JOIN @sp s ON s.EmpNo = c.SPNo
    ORDER BY c.CKey;
    UPDATE c SET CustomerID = x.CustomerID FROM @cust c JOIN sales.Customers x ON x.CustomerCode = c.Code;
    UPDATE @seq SET Used = (SELECT COUNT(*) FROM @cust) WHERE DocumentType = N'Customer';

    INSERT sales.CustomerAddresses (CustomerID, AddressType, AddressLine1, AddressLine2, City, State, PostalCode, Country, IsDefault)
    SELECT CustomerID, N'Billing', BillLine, NULL, BillCity, NULL, BillPost, N'Bangladesh', 1 FROM @cust
    UNION ALL
    SELECT CustomerID, N'Shipping', ShipLine, NULL, ShipCity, NULL, ShipPost, N'Bangladesh', 1 FROM @cust WHERE ShipLine IS NOT NULL;

    INSERT sales.SalesPrices (ProductID, CustomerGroupID, CustomerID, MinQuantity, UnitPrice, DiscountPercent, EffectiveFrom, EffectiveTo, IsActive, CreatedDate, CreatedBy)
    SELECT p.ProductID, g.CustomerGroupID, NULL, 50, 420, 0, '2026-01-01', NULL, 1, '2026-01-12T11:00:00', @uAcct
    FROM @prod p CROSS JOIN sales.CustomerGroups g WHERE p.PKey = 3 AND g.GroupName = N'Distributor'
    UNION ALL
    SELECT p.ProductID, NULL, c.CustomerID, 0, NULL, 5, '2026-07-01', '2027-06-30', 1, '2026-06-25T11:00:00', @uAcct
    FROM @prod p CROSS JOIN @cust c WHERE p.PKey = 1 AND c.CKey = 1;

    /* documents: header data (numbers follow the date order) */
    INSERT @doc (DocKey, DocType, SeqNo, DocDate, DueDate, CustKey, SPNo, Status, HeaderDisc, Ship, RefKey, Extra, Extra2, Notes, CreatedBy, CreatedAt, ActBy, ActAt) VALUES
     -- quotations (Extra = terms)
     (N'QT1', N'Quotation', 1, '2026-10-20', '2026-11-05', 5, 8, N'Rejected',  0, 0, NULL, N'Prices valid 15 days. Delivery within 10 days.', NULL,
          N'Customer chose another supplier.', @uSales1, '2026-10-20T11:00:00', @uSales1, '2026-11-06T10:00:00'),
     (N'QT2', N'Quotation', 2, '2026-11-02', '2026-11-30', 1, 8, N'Converted', 0, 0, NULL, N'Delivery within 7 days. Payment 30 days from invoice.', NULL,
          NULL, @uSales1, '2026-11-02T10:30:00', @uSales1, '2026-11-05T09:30:00'),
     (N'QT3', N'Quotation', 3, '2026-11-25', '2026-12-25', 2, 8, N'Sent',      0, 0, NULL, N'Hourly support billed monthly on actual hours.', NULL,
          N'Proposal for the 2027 IT support framework.', @uSales1, '2026-11-25T14:00:00', @uSales1, '2026-11-25T14:20:00'),
     (N'QT4', N'Quotation', 4, '2026-12-07', '2026-12-21', 4, 9, N'Draft',     0, 0, NULL, NULL, NULL,
          NULL, @uSales2, '2026-12-07T12:00:00', NULL, NULL),
     -- sales orders (Extra = customer PO; ActAt = confirmation)
     (N'SO1', N'SalesOrder', 1, '2026-11-05', '2026-11-12', 1, 8, N'Confirmed', 0, 0, N'QT2', N'MTL-PO-2026-1184', NULL, NULL,
          @uSales1, '2026-11-05T09:30:00', @uSales1, '2026-11-05T09:45:00'),
     (N'SO2', N'SalesOrder', 2, '2026-11-18', '2026-11-25', 3, 9, N'Confirmed', 0, 1500, NULL, N'KT/PO/2611/07', NULL, N'Deliver to the Pahartali warehouse.',
          @uSales2, '2026-11-18T12:00:00', @uSales2, '2026-11-18T12:10:00'),
     (N'SO3', N'SalesOrder', 3, '2026-12-06', '2026-12-15', 5, 8, N'Draft',     0, 0, NULL, NULL, NULL, NULL,
          @uSales1, '2026-12-06T15:00:00', NULL, NULL),
     -- deliveries (Extra = carrier, Extra2 = vehicle)
     (N'DN1', N'Delivery', 1, '2026-11-10', NULL, 1, NULL, N'Delivered', 0, 0, N'SO1', N'Own transport', N'DHAKA METRO-TA 11-2345', N'Received by store keeper.',
          @uAcct, '2026-11-10T16:00:00', NULL, NULL),
     (N'DN2', N'Delivery', 2, '2026-11-21', NULL, 3, NULL, N'Delivered', 0, 0, N'SO2', N'Sundarban Courier', N'CTG METRO-DA 14-0712', N'Partial delivery: 120 of 200 reams.',
          @uAcct, '2026-11-21T11:00:00', NULL, NULL),
     -- invoices (Extra = customer PO; ActAt = posting)
     (N'INV1', N'Invoice', 1, '2026-11-12', '2026-12-12', 1, 8, N'Posted', 0,    0,    N'SO1', N'MTL-PO-2026-1184', NULL, NULL, @uAcct, '2026-11-12T10:00:00', @uAcct, '2026-11-12T10:30:00'),
     (N'INV2', N'Invoice', 2, '2026-11-22', '2027-01-06', 3, 9, N'Posted', 0,    1500, N'SO2', N'KT/PO/2611/07',    NULL, N'Delivery DN-000002.', @uAcct, '2026-11-22T10:00:00', @uAcct, '2026-11-22T10:20:00'),
     (N'INV3', N'Invoice', 3, '2026-12-04', '2026-12-11', 4, 9, N'Posted', 1000, 0,    NULL,  NULL, NULL, N'Kitchen POS and back-office setup.', @uAcct, '2026-12-04T15:00:00', @uAcct, '2026-12-04T15:10:00'),
     (N'INV4', N'Invoice', 4, '2026-12-08', '2027-01-07', 2, 8, N'Draft',  0,    0,    NULL,  NULL, NULL, NULL, @uAcct, '2026-12-08T17:00:00', NULL, NULL),
     -- credit note (Extra = reason; ActAt = posting)
     (N'CN1', N'SalesReturn', 1, '2026-11-28', NULL, 3, NULL, N'Posted', 0, 0, N'INV2', N'Damaged in transit (water damage)', NULL, N'20 reams returned to stock.',
          @uAcct, '2026-11-28T11:00:00', @uAcct, '2026-11-28T11:15:00');

    INSERT @dl (DocKey, LineNum, PKey, Qty, UnitPrice, DiscPct, SrcLineNum) VALUES
     (N'QT1', 1, 1,   5, 18500, 0, NULL),
     (N'QT2', 1, 1,  10, 18500, 5, NULL), (N'QT2', 2, 2, 10, 9500, 5, NULL),
     (N'QT3', 1, 5,  40,  2500, 0, NULL), (N'QT3', 2, 6,  2, 15000, 0, NULL),
     (N'QT4', 1, 2,   4,  9500, 0, NULL),
     (N'SO1', 1, 1,  10, 18500, 5, NULL), (N'SO1', 2, 2, 10, 9500, 5, NULL),
     (N'SO2', 1, 3, 200,   420, 0, NULL), (N'SO2', 2, 4, 10, 6200, 10, NULL),
     (N'SO3', 1, 1,   2, 18500, 0, NULL), (N'SO3', 2, 2,  2, 9500, 0, NULL),
     (N'DN1', 1, 1,  10,     0, 0, 1),    (N'DN1', 2, 2, 10,    0, 0, 2),
     (N'DN2', 1, 3, 120,     0, 0, 1),
     (N'INV1', 1, 1, 10, 18500, 5, 1),    (N'INV1', 2, 2, 10, 9500, 5, 2),
     (N'INV2', 1, 3, 120,  420, 0, 1),
     (N'INV3', 1, 6,   1, 15000, 0, NULL), (N'INV3', 2, 5, 6, 2500, 0, NULL),
     (N'INV4', 1, 4,   5,  6200, 0, NULL),
     (N'CN1', 1, 3,   20,   420, 0, 1);

    -- line amounts exactly like SalesService.CalculateTotals (tax % from the product)
    UPDATE l SET TaxPct = p.TaxPct FROM @dl l JOIN @prod p ON p.PKey = l.PKey;
    UPDATE @dl SET Gross = ROUND(Qty * UnitPrice, 2);
    UPDATE @dl SET DiscAmt = ROUND(Gross * DiscPct / 100, 2);
    UPDATE @dl SET TaxAmt = ROUND((Gross - DiscAmt) * TaxPct / 100, 2);
    UPDATE @dl SET LineTotal = Gross - DiscAmt + TaxAmt;

    UPDATE d SET Number = q.Prefix + CASE WHEN LEN(CAST(d.SeqNo AS NVARCHAR(20))) >= q.PadLength THEN CAST(d.SeqNo AS NVARCHAR(20))
                                          ELSE RIGHT(REPLICATE(N'0', q.PadLength) + CAST(d.SeqNo AS NVARCHAR(20)), q.PadLength) END
    FROM @doc d JOIN @seq q ON q.DocumentType = d.DocType;
    UPDATE q SET Used = x.Cnt FROM @seq q JOIN (SELECT DocType, MAX(SeqNo) AS Cnt FROM @doc GROUP BY DocType) x ON x.DocType = q.DocumentType;

    /* ---- quotations */
    INSERT sales.SalesQuotations (QuotationNumber, QuotationDate, ValidUntil, CustomerID, SalespersonID, OrganizationID, ProjectID, Status, SubTotal,
                                  LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount, ConvertedOrderID, Notes, Terms, IsDeleted,
                                  CreatedDate, CreatedBy, UpdatedDate, UpdatedBy)
    SELECT d.Number, d.DocDate, d.DueDate, c.CustomerID, s.SalespersonID, @Org, @Proj, d.Status, t.Sub, t.Disc, d.HeaderDisc, t.Tax, d.Ship,
           t.Sub - t.Disc - d.HeaderDisc + t.Tax + d.Ship, NULL, d.Notes, d.Extra, 0, d.CreatedAt, d.CreatedBy, ISNULL(d.ActAt, d.CreatedAt), ISNULL(d.ActBy, d.CreatedBy)
    FROM @doc d JOIN @cust c ON c.CKey = d.CustKey LEFT JOIN @sp s ON s.EmpNo = d.SPNo
    CROSS APPLY (SELECT SUM(Gross) AS Sub, SUM(DiscAmt) AS Disc, SUM(TaxAmt) AS Tax FROM @dl l WHERE l.DocKey = d.DocKey) t
    WHERE d.DocType = N'Quotation' ORDER BY d.SeqNo;
    UPDATE d SET DbId = q.QuotationID FROM @doc d JOIN sales.SalesQuotations q ON q.QuotationNumber = d.Number WHERE d.DocType = N'Quotation';
    INSERT sales.SalesQuotationDetails (QuotationID, LineNumber, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TaxPercent, TaxAmount, LineTotal)
    SELECT d.DbId, l.LineNum, p.ProductID, p.Name, l.Qty, l.UnitPrice, l.DiscPct, l.DiscAmt, l.TaxPct, l.TaxAmt, l.LineTotal
    FROM @dl l JOIN @doc d ON d.DocKey = l.DocKey JOIN @prod p ON p.PKey = l.PKey WHERE d.DocType = N'Quotation' ORDER BY d.SeqNo, l.LineNum;

    /* ---- sales orders */
    INSERT sales.SalesOrders (OrderNumber, OrderDate, ExpectedDeliveryDate, CustomerID, QuotationID, SalespersonID, OrganizationID, ProjectID, CustomerPONumber,
                              ShippingAddressID, Status, SubTotal, LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount, Notes,
                              IsDeleted, ConfirmedDate, ConfirmedBy, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy)
    SELECT d.Number, d.DocDate, d.DueDate, c.CustomerID, q.DbId, s.SalespersonID, @Org, @Proj, d.Extra,
           (SELECT TOP 1 a.AddressID FROM sales.CustomerAddresses a WHERE a.CustomerID = c.CustomerID AND a.AddressType = N'Shipping' ORDER BY a.AddressID),
           d.Status, t.Sub, t.Disc, d.HeaderDisc, t.Tax, d.Ship, t.Sub - t.Disc - d.HeaderDisc + t.Tax + d.Ship, d.Notes, 0,
           CASE WHEN d.Status <> N'Draft' THEN d.ActAt END, CASE WHEN d.Status <> N'Draft' THEN d.ActBy END,
           d.CreatedAt, d.CreatedBy, ISNULL(d.ActAt, d.CreatedAt), ISNULL(d.ActBy, d.CreatedBy)
    FROM @doc d JOIN @cust c ON c.CKey = d.CustKey LEFT JOIN @sp s ON s.EmpNo = d.SPNo LEFT JOIN @doc q ON q.DocKey = d.RefKey
    CROSS APPLY (SELECT SUM(Gross) AS Sub, SUM(DiscAmt) AS Disc, SUM(TaxAmt) AS Tax FROM @dl l WHERE l.DocKey = d.DocKey) t
    WHERE d.DocType = N'SalesOrder' ORDER BY d.SeqNo;
    UPDATE d SET DbId = o.SalesOrderID FROM @doc d JOIN sales.SalesOrders o ON o.OrderNumber = d.Number WHERE d.DocType = N'SalesOrder';
    INSERT sales.SalesOrderDetails (SalesOrderID, LineNumber, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TaxPercent, TaxAmount,
                                    LineTotal, DeliveredQuantity, InvoicedQuantity)
    SELECT d.DbId, l.LineNum, p.ProductID, p.Name, l.Qty, l.UnitPrice, l.DiscPct, l.DiscAmt, l.TaxPct, l.TaxAmt, l.LineTotal, 0, 0
    FROM @dl l JOIN @doc d ON d.DocKey = l.DocKey JOIN @prod p ON p.PKey = l.PKey WHERE d.DocType = N'SalesOrder' ORDER BY d.SeqNo, l.LineNum;
    -- converted quotation -> order link (SalesRepository.ConvertQuotationToOrderAsync)
    UPDATE q SET ConvertedOrderID = o.DbId
    FROM sales.SalesQuotations q JOIN @doc qd ON qd.DbId = q.QuotationID AND qd.DocType = N'Quotation'
    JOIN @doc o ON o.RefKey = qd.DocKey AND o.DocType = N'SalesOrder';

    /* ---- deliveries */
    INSERT sales.Deliveries (DeliveryNumber, DeliveryDate, SalesOrderID, CustomerID, ShippingAddress, CarrierName, VehicleNumber, TrackingNumber, Status, Notes,
                             CreatedDate, CreatedBy)
    SELECT d.Number, d.DocDate, o.DbId, c.CustomerID,
           ISNULL(c.ShipLine + N', ' + c.ShipCity + N' ' + c.ShipPost, c.BillLine + N', ' + c.BillCity + N' ' + c.BillPost),
           d.Extra, d.Extra2, NULL, N'Delivered', d.Notes, d.CreatedAt, d.CreatedBy
    FROM @doc d JOIN @doc o ON o.DocKey = d.RefKey JOIN @cust c ON c.CKey = d.CustKey
    WHERE d.DocType = N'Delivery' ORDER BY d.SeqNo;
    UPDATE d SET DbId = x.DeliveryID FROM @doc d JOIN sales.Deliveries x ON x.DeliveryNumber = d.Number WHERE d.DocType = N'Delivery';
    INSERT sales.DeliveryDetails (DeliveryID, SalesOrderDetailID, ProductID, Quantity)
    SELECT d.DbId, sod.SalesOrderDetailID, p.ProductID, l.Qty
    FROM @dl l JOIN @doc d ON d.DocKey = l.DocKey AND d.DocType = N'Delivery'
    JOIN @doc o ON o.DocKey = d.RefKey
    JOIN sales.SalesOrderDetails sod ON sod.SalesOrderID = o.DbId AND sod.LineNumber = l.SrcLineNum
    JOIN @prod p ON p.PKey = l.PKey;
    UPDATE sod SET DeliveredQuantity = sod.DeliveredQuantity + x.Qty
    FROM sales.SalesOrderDetails sod
    JOIN (SELECT dd.SalesOrderDetailID, SUM(dd.Quantity) AS Qty FROM sales.DeliveryDetails dd GROUP BY dd.SalesOrderDetailID) x
      ON x.SalesOrderDetailID = sod.SalesOrderDetailID;

    /* ---- invoices (created as Draft, then posted) */
    INSERT sales.SalesInvoices (InvoiceNumber, InvoiceDate, DueDate, CustomerID, SalesOrderID, SalespersonID, OrganizationID, ProjectID, CustomerPONumber,
                                BillingAddress, Status, SubTotal, LineDiscountAmount, HeaderDiscountAmount, TaxAmount, ShippingCharge, TotalAmount,
                                PaidAmount, CreditedAmount, TransactionID, Notes, IsDeleted, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy)
    SELECT d.Number, d.DocDate, d.DueDate, c.CustomerID, o.DbId, s.SalespersonID, @Org, @Proj, d.Extra,
           c.BillLine + N', ' + c.BillCity + N' ' + c.BillPost, N'Draft', t.Sub, t.Disc, d.HeaderDisc, t.Tax, d.Ship,
           t.Sub - t.Disc - d.HeaderDisc + t.Tax + d.Ship, 0, 0, NULL, d.Notes, 0, d.CreatedAt, d.CreatedBy, d.CreatedAt, d.CreatedBy
    FROM @doc d JOIN @cust c ON c.CKey = d.CustKey LEFT JOIN @sp s ON s.EmpNo = d.SPNo LEFT JOIN @doc o ON o.DocKey = d.RefKey
    CROSS APPLY (SELECT SUM(Gross) AS Sub, SUM(DiscAmt) AS Disc, SUM(TaxAmt) AS Tax FROM @dl l WHERE l.DocKey = d.DocKey) t
    WHERE d.DocType = N'Invoice' ORDER BY d.SeqNo;
    UPDATE d SET DbId = x.InvoiceID FROM @doc d JOIN sales.SalesInvoices x ON x.InvoiceNumber = d.Number WHERE d.DocType = N'Invoice';
    INSERT sales.SalesInvoiceDetails (InvoiceID, LineNumber, SalesOrderDetailID, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount,
                                      TaxPercent, TaxAmount, LineTotal, RevenueAccountID)
    SELECT d.DbId, l.LineNum, sod.SalesOrderDetailID, p.ProductID, p.Name, l.Qty, l.UnitPrice, l.DiscPct, l.DiscAmt, l.TaxPct, l.TaxAmt, l.LineTotal,
           x.RevenueAccountID
    FROM @dl l JOIN @doc d ON d.DocKey = l.DocKey AND d.DocType = N'Invoice'
    JOIN @prod p ON p.PKey = l.PKey
    JOIN sales.Products x ON x.ProductID = p.ProductID
    LEFT JOIN @doc o ON o.DocKey = d.RefKey
    LEFT JOIN sales.SalesOrderDetails sod ON sod.SalesOrderID = o.DbId AND sod.LineNumber = l.SrcLineNum
    ORDER BY d.SeqNo, l.LineNum;

    -- posting (SalesService.PostInvoiceAsync / SalesRepository.PostInvoiceAsync)
    UPDATE i SET Status = N'Posted', PostedDate = d.ActAt, PostedBy = d.ActBy, UpdatedDate = d.ActAt, UpdatedBy = d.ActBy
    FROM sales.SalesInvoices i JOIN @doc d ON d.DbId = i.InvoiceID AND d.DocType = N'Invoice' WHERE d.Status = N'Posted';
    UPDATE sod SET InvoicedQuantity = sod.InvoicedQuantity + x.Qty
    FROM sales.SalesOrderDetails sod
    JOIN (SELECT idt.SalesOrderDetailID, SUM(idt.Quantity) AS Qty
          FROM sales.SalesInvoiceDetails idt JOIN sales.SalesInvoices i ON i.InvoiceID = idt.InvoiceID
          WHERE i.Status = N'Posted' AND idt.SalesOrderDetailID IS NOT NULL GROUP BY idt.SalesOrderDetailID) x
      ON x.SalesOrderDetailID = sod.SalesOrderDetailID;
    IF EXISTS (SELECT 1 FROM sales.SalesOrderDetails WHERE InvoicedQuantity > Quantity OR DeliveredQuantity > Quantity)
    BEGIN
        ;THROW 50086, N'Seed sales order quantities are inconsistent (invoiced / delivered more than ordered).', 1;
    END

    SELECT @i = MIN(SeqNo) FROM @doc WHERE DocType = N'Invoice' AND Status = N'Posted';
    WHILE @i IS NOT NULL
    BEGIN
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
        SELECT i.InvoiceDate, i.InvoiceNumber, LEFT(N'Sales invoice ' + i.InvoiceNumber + N' - ' + c.CustomerName, 255), N'Posted', d.ActBy, d.ActAt
        FROM @doc d JOIN sales.SalesInvoices i ON i.InvoiceID = d.DbId JOIN sales.Customers c ON c.CustomerID = i.CustomerID
        WHERE d.DocType = N'Invoice' AND d.SeqNo = @i;
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        SELECT @invId = DbId FROM @doc WHERE DocType = N'Invoice' AND SeqNo = @i;

        INSERT @jd (JNo, AccountID, Debit, Credit)
        SELECT @jno, ISNULL(c.ReceivableAccountID, @aRecv), i.TotalAmount, 0
        FROM sales.SalesInvoices i JOIN sales.Customers c ON c.CustomerID = i.CustomerID WHERE i.InvoiceID = @invId
        UNION ALL
        SELECT @jno, ISNULL(idt.RevenueAccountID, @aRev), 0, ROUND(idt.Quantity * idt.UnitPrice, 2) - idt.DiscountAmount
        FROM sales.SalesInvoiceDetails idt WHERE idt.InvoiceID = @invId
        UNION ALL
        SELECT @jno, @aVat, 0, i.TaxAmount FROM sales.SalesInvoices i WHERE i.InvoiceID = @invId AND i.TaxAmount > 0
        UNION ALL
        SELECT @jno, @aFreight, 0, i.ShippingCharge FROM sales.SalesInvoices i WHERE i.InvoiceID = @invId AND i.ShippingCharge > 0
        UNION ALL
        SELECT @jno, @aDisc, i.HeaderDiscountAmount, 0 FROM sales.SalesInvoices i WHERE i.InvoiceID = @invId AND i.HeaderDiscountAmount > 0;
        INSERT @jref (JNo, RefTable, RefId) VALUES (@jno, N'sales.SalesInvoices', @invId);

        SELECT @i = MIN(SeqNo) FROM @doc WHERE DocType = N'Invoice' AND Status = N'Posted' AND SeqNo > @i;
    END

    -- order status after delivery / invoicing (SalesRepository.RefreshOrderStatusAsync)
    UPDATE o SET Status = CASE WHEN EXISTS (
                     SELECT 1 FROM sales.SalesOrderDetails d JOIN sales.Products p ON p.ProductID = d.ProductID
                     WHERE d.SalesOrderID = o.SalesOrderID
                       AND (d.InvoicedQuantity < d.Quantity OR (p.ProductType = N'Goods' AND d.DeliveredQuantity < d.Quantity))) THEN N'Confirmed' ELSE N'Closed' END
    FROM sales.SalesOrders o WHERE o.Status IN (N'Confirmed', N'Closed');

    /* ---- credit note (posted) */
    INSERT sales.SalesReturns (ReturnNumber, ReturnDate, CustomerID, InvoiceID, ReturnType, Reason, OrganizationID, ProjectID, Status, SubTotal, TaxAmount,
                               TotalAmount, AllocatedAmount, TransactionID, Notes, IsDeleted, PostedDate, PostedBy, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy)
    SELECT d.Number, d.DocDate, c.CustomerID, inv.DbId, N'GoodsReturn', d.Extra, @Org, @Proj, N'Posted', t.Sub, t.Tax, t.Sub - t.Disc + t.Tax, 0, NULL,
           d.Notes, 0, d.ActAt, d.ActBy, d.CreatedAt, d.CreatedBy, d.ActAt, d.ActBy
    FROM @doc d JOIN @cust c ON c.CKey = d.CustKey JOIN @doc inv ON inv.DocKey = d.RefKey
    CROSS APPLY (SELECT SUM(Gross) AS Sub, SUM(DiscAmt) AS Disc, SUM(TaxAmt) AS Tax FROM @dl l WHERE l.DocKey = d.DocKey) t
    WHERE d.DocType = N'SalesReturn' ORDER BY d.SeqNo;
    UPDATE d SET DbId = r.SalesReturnID FROM @doc d JOIN sales.SalesReturns r ON r.ReturnNumber = d.Number WHERE d.DocType = N'SalesReturn';
    INSERT sales.SalesReturnDetails (SalesReturnID, LineNumber, InvoiceDetailID, ProductID, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount,
                                     TaxPercent, TaxAmount, LineTotal)
    SELECT d.DbId, l.LineNum, idt.InvoiceDetailID, p.ProductID, p.Name, l.Qty, l.UnitPrice, l.DiscPct, l.DiscAmt, l.TaxPct, l.TaxAmt, l.LineTotal
    FROM @dl l JOIN @doc d ON d.DocKey = l.DocKey AND d.DocType = N'SalesReturn'
    JOIN @doc inv ON inv.DocKey = d.RefKey
    JOIN sales.SalesInvoiceDetails idt ON idt.InvoiceID = inv.DbId AND idt.LineNumber = l.SrcLineNum
    JOIN @prod p ON p.PKey = l.PKey;

    SELECT @i = MIN(SeqNo) FROM @doc WHERE DocType = N'SalesReturn' AND Status = N'Posted';
    WHILE @i IS NOT NULL
    BEGIN
        -- SalesService.PostReturnAsync: Dr sales returns (net) + Dr output VAT / Cr receivable
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
        SELECT r.ReturnDate, r.ReturnNumber, LEFT(N'Credit note ' + r.ReturnNumber + N' - ' + c.CustomerName + ISNULL(N' / ' + i.InvoiceNumber, N''), 255),
               N'Posted', d.ActBy, d.ActAt
        FROM @doc d JOIN sales.SalesReturns r ON r.SalesReturnID = d.DbId JOIN sales.Customers c ON c.CustomerID = r.CustomerID
        LEFT JOIN sales.SalesInvoices i ON i.InvoiceID = r.InvoiceID
        WHERE d.DocType = N'SalesReturn' AND d.SeqNo = @i;
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit)
        SELECT @jno, @aRet, r.TotalAmount - r.TaxAmount, 0 FROM sales.SalesReturns r JOIN @doc d ON d.DbId = r.SalesReturnID AND d.DocType = N'SalesReturn' WHERE d.SeqNo = @i
        UNION ALL
        SELECT @jno, ISNULL(c.ReceivableAccountID, @aRecv), 0, r.TotalAmount
        FROM sales.SalesReturns r JOIN @doc d ON d.DbId = r.SalesReturnID AND d.DocType = N'SalesReturn' JOIN sales.Customers c ON c.CustomerID = r.CustomerID WHERE d.SeqNo = @i
        UNION ALL
        SELECT @jno, @aVat, r.TaxAmount, 0 FROM sales.SalesReturns r JOIN @doc d ON d.DbId = r.SalesReturnID AND d.DocType = N'SalesReturn' WHERE d.SeqNo = @i AND r.TaxAmount > 0;
        INSERT @jref (JNo, RefTable, RefId) SELECT @jno, N'sales.SalesReturns', DbId FROM @doc WHERE DocType = N'SalesReturn' AND SeqNo = @i;

        SELECT @i = MIN(SeqNo) FROM @doc WHERE DocType = N'SalesReturn' AND Status = N'Posted' AND SeqNo > @i;
    END

    /* ---- customer receipts (SalesService.ReceivePaymentAsync: Dr deposit account / Cr receivable) */
    INSERT @rcpt (RKey, SeqNo, PayDate, CustKey, Amount, Method, RefNo, ChequeNo, ChequeDate, Notes, CreatedAt) VALUES
     (N'R1', 1, '2026-12-01', 1, 305900, N'Bank',   N'DBBL-TRF-778812', NULL,         NULL,         N'Full settlement of INV-000001.',           '2026-12-01T12:00:00'),
     (N'R2', 2, '2026-12-03', 3,  30000, N'Cheque', N'IBBL Agrabad',    N'CHQ-004512', '2026-12-03', N'Part payment against INV-000002.',         '2026-12-03T15:00:00'),
     (N'R3', 3, '2026-12-08', 2,  50000, N'Bank',   N'EBL-TRF-120934',  NULL,         NULL,         N'Advance against quotation QT-000003.',     '2026-12-08T13:00:00');
    UPDATE r SET Number = q.Prefix + CASE WHEN LEN(CAST(r.SeqNo AS NVARCHAR(20))) >= q.PadLength THEN CAST(r.SeqNo AS NVARCHAR(20))
                                          ELSE RIGHT(REPLICATE(N'0', q.PadLength) + CAST(r.SeqNo AS NVARCHAR(20)), q.PadLength) END
    FROM @rcpt r CROSS JOIN (SELECT Prefix, PadLength FROM @seq WHERE DocumentType = N'Payment') q;
    UPDATE @seq SET Used = (SELECT MAX(SeqNo) FROM @rcpt) WHERE DocumentType = N'Payment';

    INSERT sales.CustomerPayments (PaymentNumber, PaymentDate, CustomerID, Amount, AllocatedAmount, PaymentMethod, DepositAccountID, ReferenceNumber, ChequeNumber,
                                   ChequeDate, OrganizationID, ProjectID, Status, TransactionID, Notes, CreatedDate, CreatedBy)
    SELECT r.Number, r.PayDate, c.CustomerID, r.Amount, 0, r.Method, @aDeposit, r.RefNo, r.ChequeNo, r.ChequeDate, @Org, @Proj, N'Posted', NULL, r.Notes,
           r.CreatedAt, @uAcct
    FROM @rcpt r JOIN @cust c ON c.CKey = r.CustKey ORDER BY r.SeqNo;
    UPDATE r SET PaymentID = p.PaymentID FROM @rcpt r JOIN sales.CustomerPayments p ON p.PaymentNumber = r.Number;

    SELECT @i = MIN(SeqNo) FROM @rcpt;
    WHILE @i IS NOT NULL
    BEGIN
        INSERT @jh (TransactionDate, ReferenceNumber, Description, Status, CreatedBy, CreatedDate)
        SELECT r.PayDate, r.Number, LEFT(N'Customer payment - ' + c.Name + N' (' + r.Method + ISNULL(N' ' + NULLIF(LTRIM(RTRIM(r.RefNo)), N''), N'') + N')', 255),
               N'Posted', @uAcct, r.CreatedAt
        FROM @rcpt r JOIN @cust c ON c.CKey = r.CustKey WHERE r.SeqNo = @i;
        SET @jno = (SELECT MAX(JNo) FROM @jh);
        INSERT @jd (JNo, AccountID, Debit, Credit)
        SELECT @jno, @aDeposit, r.Amount, 0 FROM @rcpt r WHERE r.SeqNo = @i
        UNION ALL
        SELECT @jno, ISNULL(x.ReceivableAccountID, @aRecv), 0, r.Amount FROM @rcpt r JOIN @cust c ON c.CKey = r.CustKey
        JOIN sales.Customers x ON x.CustomerID = c.CustomerID WHERE r.SeqNo = @i;
        INSERT @jref (JNo, RefTable, RefId) SELECT @jno, N'sales.CustomerPayments', PaymentID FROM @rcpt WHERE SeqNo = @i;
        SELECT @i = MIN(SeqNo) FROM @rcpt WHERE SeqNo > @i;
    END

    /* ---- allocations (SalesRepository.AllocateInternalAsync) and invoice / commission recalculation */
    INSERT @alloc (Ord, SrcType, SrcKey, InvKey, Amount, AllocDate) VALUES
     (1, 'R', N'CN1', N'INV2',   8820, '2026-11-28'),
     (2, 'P', N'R1',  N'INV1', 305900, '2026-12-01'),
     (3, 'P', N'R2',  N'INV2',  30000, '2026-12-03');

    SELECT @i = MIN(Ord) FROM @alloc;
    WHILE @i IS NOT NULL
    BEGIN
        SELECT @invId = d.DbId, @amt = a.Amount FROM @alloc a JOIN @doc d ON d.DocKey = a.InvKey WHERE a.Ord = @i;
        IF @amt > (SELECT BalanceDue FROM sales.SalesInvoices WHERE InvoiceID = @invId AND Status IN (N'Posted', N'PartiallyPaid'))
           OR NOT EXISTS (SELECT 1 FROM sales.SalesInvoices WHERE InvoiceID = @invId AND Status IN (N'Posted', N'PartiallyPaid'))
        BEGIN
            ;THROW 50087, N'Seed allocation exceeds the invoice balance or the invoice is not open.', 1;
        END

        IF (SELECT SrcType FROM @alloc WHERE Ord = @i) = 'P'
        BEGIN
            UPDATE p SET AllocatedAmount = p.AllocatedAmount + a.Amount
            FROM sales.CustomerPayments p JOIN @rcpt r ON r.PaymentID = p.PaymentID JOIN @alloc a ON a.SrcKey = r.RKey
            WHERE a.Ord = @i AND p.Status = N'Posted' AND p.AllocatedAmount + a.Amount <= p.Amount;
            IF @@ROWCOUNT = 0 BEGIN ;THROW 50088, N'Seed allocation exceeds the unallocated payment amount.', 1; END
            INSERT sales.PaymentAllocations (PaymentID, SalesReturnID, InvoiceID, Amount, AllocationDate, IsActive, CreatedDate, CreatedBy)
            SELECT r.PaymentID, NULL, @invId, a.Amount, a.AllocDate, 1, r.CreatedAt, @uAcct
            FROM @alloc a JOIN @rcpt r ON r.RKey = a.SrcKey WHERE a.Ord = @i;
        END
        ELSE
        BEGIN
            UPDATE x SET AllocatedAmount = x.AllocatedAmount + a.Amount
            FROM sales.SalesReturns x JOIN @doc d ON d.DbId = x.SalesReturnID AND d.DocType = N'SalesReturn' JOIN @alloc a ON a.SrcKey = d.DocKey
            WHERE a.Ord = @i AND x.Status = N'Posted' AND x.AllocatedAmount + a.Amount <= x.TotalAmount;
            IF @@ROWCOUNT = 0 BEGIN ;THROW 50089, N'Seed credit note allocation exceeds the credit note amount.', 1; END
            INSERT sales.PaymentAllocations (PaymentID, SalesReturnID, InvoiceID, Amount, AllocationDate, IsActive, CreatedDate, CreatedBy)
            SELECT NULL, d.DbId, @invId, a.Amount, a.AllocDate, 1, d.ActAt, @uAcct
            FROM @alloc a JOIN @doc d ON d.DocKey = a.SrcKey AND d.DocType = N'SalesReturn' WHERE a.Ord = @i;
        END

        -- SalesRepository.RecalculateInvoiceAsync (paid / credited amounts, status, salesperson commission when fully paid)
        UPDATE i
        SET PaidAmount = x.Paid, CreditedAmount = x.Credited,
            Status = CASE WHEN i.Status IN (N'Draft', N'Cancelled') THEN i.Status
                          WHEN i.TotalAmount - x.Paid - x.Credited <= 0 THEN N'Paid'
                          WHEN x.Paid + x.Credited > 0 THEN N'PartiallyPaid'
                          ELSE N'Posted' END,
            UpdatedDate = (SELECT CAST(AllocDate AS DATETIME) FROM @alloc WHERE Ord = @i)
        FROM sales.SalesInvoices i
        CROSS APPLY (SELECT ISNULL(SUM(CASE WHEN a.PaymentID IS NOT NULL THEN a.Amount END), 0) AS Paid,
                            ISNULL(SUM(CASE WHEN a.SalesReturnID IS NOT NULL THEN a.Amount END), 0) AS Credited
                     FROM sales.PaymentAllocations a WHERE a.InvoiceID = i.InvoiceID AND a.IsActive = 1) x
        WHERE i.InvoiceID = @invId;

        IF EXISTS (SELECT 1 FROM sales.SalesInvoices i JOIN sales.Salespersons sp ON sp.SalespersonID = i.SalespersonID AND sp.IsActive = 1
                   WHERE i.InvoiceID = @invId AND i.Status = N'Paid' AND sp.CommissionPercent > 0)
           AND NOT EXISTS (SELECT 1 FROM sales.SalesCommissions WHERE InvoiceID = @invId)
        BEGIN
            INSERT sales.SalesCommissions (SalespersonID, InvoiceID, BaseAmount, CommissionPercent, CommissionAmount, Status, CreatedDate, CreatedBy)
            SELECT i.SalespersonID, i.InvoiceID, b.Base, sp.CommissionPercent, ROUND(b.Base * sp.CommissionPercent / 100, 2), N'Pending',
                   (SELECT CAST(AllocDate AS DATETIME) FROM @alloc WHERE Ord = @i), @uAcct
            FROM sales.SalesInvoices i
            JOIN sales.Salespersons sp ON sp.SalespersonID = i.SalespersonID
            CROSS APPLY (SELECT (i.TotalAmount - i.TaxAmount - i.ShippingCharge)
                                - ISNULL((SELECT SUM(r.TotalAmount - r.TaxAmount) FROM sales.SalesReturns r
                                          WHERE r.InvoiceID = i.InvoiceID AND r.Status = N'Posted'), 0) AS Base) b
            WHERE i.InvoiceID = @invId AND b.Base > 0;
        END

        SELECT @i = MIN(Ord) FROM @alloc WHERE Ord > @i;
    END

    /* ---- document numbering continues after the seeded documents */
    UPDATE d SET NextNumber = q.Used + 1
    FROM sales.DocumentSequences d JOIN @seq q ON q.DocumentType = d.DocumentType WHERE q.Used > 0;

    /* ============================================================ 8. write all journals (as JournalWriter.InsertAsync) and link them */
    IF EXISTS (SELECT 1 FROM @jd WHERE AccountID IS NULL OR Debit < 0 OR Credit < 0)
    BEGIN
        ;THROW 50090, N'A seed journal line has no account or a negative amount.', 1;
    END
    IF EXISTS (SELECT JNo FROM @jd GROUP BY JNo HAVING SUM(Debit) <> SUM(Credit))
    BEGIN
        ;THROW 50091, N'A seed journal is not balanced.', 1;
    END
    IF EXISTS (SELECT 1 FROM @jh h WHERE (SELECT COUNT(*) FROM (SELECT d.AccountID FROM @jd d WHERE d.JNo = h.JNo AND (d.Debit <> 0 OR d.Credit <> 0)
                                                               GROUP BY d.AccountID, CASE WHEN d.Debit > 0 THEN 1 ELSE 0 END) q) < 2)
    BEGIN
        ;THROW 50092, N'A seed journal has fewer than two lines.', 1;
    END

    SET @j = (SELECT TOP 1 JNo FROM @jh ORDER BY TransactionDate, CreatedDate, JNo);
    WHILE @j IS NOT NULL
    BEGIN
        INSERT Account.Transactions (OrganizationID, ProjectID, TransactionDate, Description, ReferenceNumber, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy,
                                     IsActive, IsDeleted, Status)
        SELECT @Org, @Proj, TransactionDate, Description, ReferenceNumber, CreatedDate, CreatedBy, UpdatedDate, UpdatedBy, 1, 0, Status
        FROM @jh WHERE JNo = @j;
        SET @tid = SCOPE_IDENTITY();
        UPDATE @jh SET TransactionID = @tid WHERE JNo = @j;

        INSERT Account.TransactionDetails (TransactionID, AccountID, GroupID, Debit, Credit, CreatedDate, CreatedBy, IsDeleted)
        SELECT @tid, d.AccountID, 1, SUM(d.Debit), SUM(d.Credit), h.CreatedDate, h.CreatedBy, 0
        FROM @jd d JOIN @jh h ON h.JNo = d.JNo
        WHERE d.JNo = @j AND (d.Debit <> 0 OR d.Credit <> 0)
        GROUP BY d.AccountID, CASE WHEN d.Debit > 0 THEN 1 ELSE 0 END, h.CreatedDate, h.CreatedBy
        ORDER BY MIN(d.Seq);

        SET @j = (SELECT TOP 1 h.JNo FROM @jh h WHERE h.TransactionID IS NULL ORDER BY h.TransactionDate, h.CreatedDate, h.JNo);
    END

    UPDATE x SET TransactionId = h.TransactionID FROM payroll.Payrolls x
        JOIN @jref r ON r.RefTable = N'payroll.Payrolls' AND r.RefId = x.PayrollId JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET TransactionId = h.TransactionID FROM payroll.SalaryPayments x
        JOIN @jref r ON r.RefTable = N'payroll.SalaryPayments' AND r.RefId = x.PaymentId JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET AccountingTransactionId = h.TransactionID FROM payroll.LoanTransactions x
        JOIN @jref r ON r.RefTable = N'payroll.LoanTransactions' AND r.RefId = x.LoanTransactionID JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET DisbursementTransactionId = h.TransactionID FROM payroll.EmployeeLoans x
        JOIN @jref r ON r.RefTable = N'payroll.EmployeeLoans' AND r.RefId = x.LoanId JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET TransactionID = h.TransactionID FROM sales.SalesInvoices x
        JOIN @jref r ON r.RefTable = N'sales.SalesInvoices' AND r.RefId = x.InvoiceID JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET TransactionID = h.TransactionID FROM sales.SalesReturns x
        JOIN @jref r ON r.RefTable = N'sales.SalesReturns' AND r.RefId = x.SalesReturnID JOIN @jh h ON h.JNo = r.JNo;
    UPDATE x SET TransactionID = h.TransactionID FROM sales.CustomerPayments x
        JOIN @jref r ON r.RefTable = N'sales.CustomerPayments' AND r.RefId = x.PaymentID JOIN @jh h ON h.JNo = r.JNo;

    /* ============================================================ 9. verification (inside the transaction) */
    SET @msg = N'';
    IF EXISTS (SELECT TransactionID FROM Account.TransactionDetails WHERE IsDeleted = 0 GROUP BY TransactionID HAVING SUM(Debit) <> SUM(Credit))
        SET @msg += N'unbalanced journal; ';
    IF EXISTS (SELECT 1 FROM Account.Transactions WHERE CreatedBy IS NULL)
        SET @msg += N'journal without creator; ';
    IF EXISTS (SELECT 1 FROM payroll.Payrolls p WHERE p.NetSalary <> p.GrossSalary - p.TotalDeduction
                  OR p.GrossSalary <> (SELECT ISNULL(SUM(d.Amount), 0) FROM payroll.PayrollDetails d WHERE d.PayrollId = p.PayrollId AND d.ComponentType = 'Earning')
                  OR p.TotalDeduction <> (SELECT ISNULL(SUM(d.Amount), 0) FROM payroll.PayrollDetails d WHERE d.PayrollId = p.PayrollId AND d.ComponentType = 'Deduction'))
        SET @msg += N'payroll totals; ';
    IF EXISTS (SELECT 1 FROM payroll.Payrolls p WHERE p.PaidAmount <> (SELECT ISNULL(SUM(sp.Amount), 0) FROM payroll.SalaryPayments sp WHERE sp.PayrollId = p.PayrollId AND sp.Status = 'Paid'))
        SET @msg += N'payroll paid amount; ';
    IF EXISTS (SELECT 1 FROM payroll.Payrolls WHERE (Status IN ('Approved', 'PartiallyPaid', 'Paid') AND TransactionId IS NULL)
                                                 OR (Status NOT IN ('Approved', 'PartiallyPaid', 'Paid') AND TransactionId IS NOT NULL))
        SET @msg += N'payroll journal link; ';
    IF EXISTS (SELECT 1 FROM payroll.SalaryPayments WHERE TransactionId IS NULL)
        SET @msg += N'salary payment journal link; ';
    IF EXISTS (SELECT 1 FROM payroll.EmployeeLoans l WHERE l.Status IN ('Active', 'Closed')
                  AND l.RemainingBalance <> l.PrincipalAmount - (SELECT ISNULL(SUM(t.Amount), 0) FROM payroll.LoanTransactions t WHERE t.LoanId = l.LoanId AND t.TransactionType = N'Installment'))
        SET @msg += N'loan balance; ';
    IF EXISTS (SELECT 1 FROM payroll.LoanTransactions WHERE AccountingTransactionId IS NULL)
        SET @msg += N'loan ledger journal link; ';
    IF EXISTS (SELECT 1 FROM sales.SalesInvoices i
               WHERE i.PaidAmount <> (SELECT ISNULL(SUM(a.Amount), 0) FROM sales.PaymentAllocations a WHERE a.InvoiceID = i.InvoiceID AND a.IsActive = 1 AND a.PaymentID IS NOT NULL)
                  OR i.CreditedAmount <> (SELECT ISNULL(SUM(a.Amount), 0) FROM sales.PaymentAllocations a WHERE a.InvoiceID = i.InvoiceID AND a.IsActive = 1 AND a.SalesReturnID IS NOT NULL)
                  OR i.TotalAmount <> i.SubTotal - i.LineDiscountAmount - i.HeaderDiscountAmount + i.TaxAmount + i.ShippingCharge
                  OR (i.Status = N'Draft' AND i.TransactionID IS NOT NULL) OR (i.Status <> N'Draft' AND i.TransactionID IS NULL))
        SET @msg += N'invoice totals / links; ';
    IF EXISTS (SELECT 1 FROM sales.CustomerPayments p
               WHERE p.TransactionID IS NULL OR p.AllocatedAmount <> (SELECT ISNULL(SUM(a.Amount), 0) FROM sales.PaymentAllocations a WHERE a.PaymentID = p.PaymentID AND a.IsActive = 1))
        SET @msg += N'customer payment allocation; ';
    IF EXISTS (SELECT 1 FROM sales.SalesReturns r
               WHERE r.TransactionID IS NULL OR r.AllocatedAmount <> (SELECT ISNULL(SUM(a.Amount), 0) FROM sales.PaymentAllocations a WHERE a.SalesReturnID = r.SalesReturnID AND a.IsActive = 1))
        SET @msg += N'credit note allocation; ';
    IF EXISTS (SELECT 1 FROM sales.SalesOrderDetails d
               WHERE d.DeliveredQuantity <> (SELECT ISNULL(SUM(dd.Quantity), 0) FROM sales.DeliveryDetails dd WHERE dd.SalesOrderDetailID = d.SalesOrderDetailID)
                  OR d.InvoicedQuantity <> (SELECT ISNULL(SUM(idt.Quantity), 0) FROM sales.SalesInvoiceDetails idt JOIN sales.SalesInvoices i ON i.InvoiceID = idt.InvoiceID
                                            WHERE idt.SalesOrderDetailID = d.SalesOrderDetailID AND i.Status <> N'Draft'))
        SET @msg += N'order quantities; ';
    IF @msg <> N''
    BEGIN
        SET @msg = N'Seed verification failed: ' + @msg + N'the transaction is rolled back.';
        THROW 50099, @msg, 1;
    END

    /* record the seed in the append-only audit trail (insert only) */
    INSERT INTO security.AuditLogs (EventTime, UserId, UserName, RoleName, Module, Action, EntityName, RecordId, Description, IsSuccess)
    VALUES (SYSDATETIME(), NULL, LEFT(N'db-script: ' + SUSER_SNAME(), 256), NULL, N'Security', N'TestDataSeeded', N'Database', DB_NAME(),
            N'Script 08: test users, HR, payroll, journals and sales seed data loaded (' +
            CAST((SELECT COUNT(*) FROM @users WHERE Result = N'created') AS NVARCHAR(10)) + N' users created, ' +
            CAST((SELECT COUNT(*) FROM @jh) AS NVARCHAR(10)) + N' journals).', 1);

    COMMIT TRANSACTION;

    /* ============================================================ 10. summary */
    SELECT u.UserName, u.RoleName, u.Email, u.Result,
           CASE WHEN u.Result = N'created' THEN N'(value of @SeedPassword)' ELSE N'(unchanged)' END AS [Password]
    FROM @users u ORDER BY u.Seq;

    SELECT x.TableName, x.RowCnt FROM (
        SELECT 1 AS o, N'hr.Locations' AS TableName, COUNT(*) AS RowCnt FROM hr.Locations UNION ALL
        SELECT 2, N'hr.Departments', COUNT(*) FROM hr.Departments UNION ALL
        SELECT 3, N'hr.Designations', COUNT(*) FROM hr.Designations UNION ALL
        SELECT 4, N'hr.Employees', COUNT(*) FROM hr.Employees UNION ALL
        SELECT 5, N'hr.EmployeePaymentInfo', COUNT(*) FROM hr.EmployeePaymentInfo UNION ALL
        SELECT 6, N'hr.Holidays', COUNT(*) FROM hr.Holidays UNION ALL
        SELECT 7, N'hr.LeaveRequests', COUNT(*) FROM hr.LeaveRequests UNION ALL
        SELECT 8, N'hr.Attendance', COUNT(*) FROM hr.Attendance UNION ALL
        SELECT 9, N'hr.JobPostings / Applicants / Interviews', (SELECT COUNT(*) FROM hr.JobPostings) + (SELECT COUNT(*) FROM hr.Applicants) + (SELECT COUNT(*) FROM hr.Interviews) UNION ALL
        SELECT 10, N'payroll.EmployeeSalaryStructures', COUNT(*) FROM payroll.EmployeeSalaryStructures UNION ALL
        SELECT 11, N'payroll.PayrollPeriods', COUNT(*) FROM payroll.PayrollPeriods UNION ALL
        SELECT 12, N'payroll.Payrolls', COUNT(*) FROM payroll.Payrolls UNION ALL
        SELECT 13, N'payroll.PayrollDetails', COUNT(*) FROM payroll.PayrollDetails UNION ALL
        SELECT 14, N'payroll.PayrollAuditTrail', COUNT(*) FROM payroll.PayrollAuditTrail UNION ALL
        SELECT 15, N'payroll.SalaryPayments', COUNT(*) FROM payroll.SalaryPayments UNION ALL
        SELECT 16, N'payroll.EmployeeLoans', COUNT(*) FROM payroll.EmployeeLoans UNION ALL
        SELECT 17, N'payroll.LoanTransactions', COUNT(*) FROM payroll.LoanTransactions UNION ALL
        SELECT 18, N'Account.Transactions', COUNT(*) FROM Account.Transactions UNION ALL
        SELECT 19, N'Account.TransactionDetails', COUNT(*) FROM Account.TransactionDetails UNION ALL
        SELECT 20, N'sales.Customers', COUNT(*) FROM sales.Customers UNION ALL
        SELECT 21, N'sales.Products', COUNT(*) FROM sales.Products UNION ALL
        SELECT 22, N'sales.SalesQuotations', COUNT(*) FROM sales.SalesQuotations UNION ALL
        SELECT 23, N'sales.SalesOrders', COUNT(*) FROM sales.SalesOrders UNION ALL
        SELECT 24, N'sales.Deliveries', COUNT(*) FROM sales.Deliveries UNION ALL
        SELECT 25, N'sales.SalesInvoices', COUNT(*) FROM sales.SalesInvoices UNION ALL
        SELECT 26, N'sales.CustomerPayments', COUNT(*) FROM sales.CustomerPayments UNION ALL
        SELECT 27, N'sales.SalesReturns', COUNT(*) FROM sales.SalesReturns UNION ALL
        SELECT 28, N'sales.PaymentAllocations', COUNT(*) FROM sales.PaymentAllocations UNION ALL
        SELECT 29, N'sales.SalesCommissions', COUNT(*) FROM sales.SalesCommissions
    ) x ORDER BY x.o;

    SELECT pp.Name AS Period, pp.Status AS PeriodStatus, p.Status AS PayrollStatus, COUNT(*) AS Payrolls, SUM(p.NetSalary) AS NetSalary, SUM(p.PaidAmount) AS Paid
    FROM payroll.Payrolls p JOIN payroll.PayrollPeriods pp ON pp.PeriodId = p.PeriodId
    GROUP BY pp.StartDate, pp.Name, pp.Status, p.Status ORDER BY pp.StartDate, p.Status;

    PRINT N'Script 08 completed: seed data loaded into database [' + DB_NAME() + N'].';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'Script 08 FAILED - all changes were rolled back.';
    THROW;
END CATCH
GO
