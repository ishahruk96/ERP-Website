/* =====================================================================================
   SCRIPT 07 : Reset business / test data  -  FOR A SEPARATE TEST DATABASE ONLY
   -------------------------------------------------------------------------------------
   Removes the business and test data of the HR, Payroll, Sales and journal modules so that
   script 08 can load a fresh, consistent data set. Nothing is dropped; only rows are deleted.

   !!  NEVER run this on the live / production database.                                  !!
   !!  It refuses to run on master / model / msdb / tempdb and on databases named CRM,     !!
   !!  ERP or ERPdb, and only runs when @ConfirmDatabase below equals the current database. !!
   !!  Take a backup of the test database first.                                           !!

   PRESERVED (not touched):
     security.*            users, memberships, roles, user-role assignments, role / user
                           permissions, modules, user projects, sessions, contacts, applications
     security.AuditLogs    append-only audit trail (UPDATE / DELETE are blocked by trigger);
                           one row "TestDataReset" is ADDED to record this reset
     Account.AccountTypes, Account.AccountHeads, Account.Accounts      chart of accounts
     Account.AccountMappings                                           posting setup
     Account.Organizations, Account.Projects       referenced by user permissions / projects
     payroll.SalaryComponents                      payroll configuration (linked to account heads)
     hr.LeaveTypes                                 leave configuration
     sales.DocumentSequences                       rows kept, counters set back to 1

   DELETED (in foreign-key order, children first):
     sales    PaymentAllocations, SalesCommissions, SalesReturnDetails, SalesReturns,
              CustomerPayments, SalesInvoiceDetails, SalesInvoices, DeliveryDetails, Deliveries,
              SalesOrderDetails, SalesOrders, SalesQuotationDetails, SalesQuotations,
              SalesPrices, CustomerAddresses, Customers, Salespersons, Products, CustomerGroups
     payroll  LoanTransactions, SalaryPayments, PayrollAuditTrail, PayrollDetails, Payrolls,
              BonusEntries, OvertimeEntries, EmployeeLoans, EmployeeSalaryStructures,
              Payslips, SalarySetup, TaxBenefits, PayrollPeriods
     hr       Interviews, Applicants, JobPostings, Appraisals, Feedbacks, KPIs, LeaveRequests,
              Attendance, EmployeeDocuments, EmployeePaymentInfo, Employees, Designations,
              Departments, Locations, Holidays
     Account  TransactionAdjustments, TransactionDetails, Transactions (all journals: manual
              and automatic - payroll, salary payment, loan, sales postings)

   SAFETY
     * Everything runs in ONE transaction (SET XACT_ABORT ON + TRY/CATCH): on any error all
       changes are rolled back and the error is re-raised.
     * Before deleting, the script checks sys.foreign_keys: if any table that is NOT in the
       list above references a table that is deleted (an object unknown to this script), it
       stops without changing anything.
     * Identity counters of the emptied tables are set back so new rows start at 1.

   HOW TO RUN (SSMS): connect to the TEST database, set @ConfirmDatabase to its name, execute.
   sqlcmd:  sqlcmd -S <server> -d <TestDb> -E -I -b -i "07_Reset_Test_Data.sql"
            (after editing @ConfirmDatabase; -I = QUOTED_IDENTIFIER ON)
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

DECLARE @ConfirmDatabase SYSNAME = N'';   -- <<< type the name of the TEST database here, e.g. N'ERP_Test'
DECLARE @db SYSNAME = DB_NAME();

/* ---------------------------------------------------------------- 0. guards */
IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb', N'CRM', N'ERP', N'ERPdb')
BEGIN
    RAISERROR(N'Script 07 refuses to run on database [%s] (system or live database name). Nothing was changed.', 16, 1, @db);
    RETURN;
END
IF ISNULL(@ConfirmDatabase, N'') <> DB_NAME()
BEGIN
    RAISERROR(N'Set @ConfirmDatabase to the name of the current TEST database ([%s]) to confirm the reset. Nothing was changed.', 16, 1, @db);
    RETURN;
END
IF OBJECT_ID(N'sales.SalesInvoices', N'U') IS NULL OR OBJECT_ID(N'payroll.LoanTransactions', N'U') IS NULL
   OR OBJECT_ID(N'hr.EmployeePaymentInfo', N'U') IS NULL OR OBJECT_ID(N'Account.TransactionAdjustments', N'U') IS NULL
BEGIN
    RAISERROR(N'This database does not have the ERP schema of scripts 01-04 (sales / payroll / hr / Account tables). Nothing was changed.', 16, 1);
    RETURN;
END

/* the tables this script empties */
DECLARE @reset TABLE (Seq INT IDENTITY(1,1) PRIMARY KEY, TableName SYSNAME NOT NULL UNIQUE, RowsDeleted INT NULL);
INSERT @reset (TableName) VALUES
 (N'sales.PaymentAllocations'), (N'sales.SalesCommissions'), (N'sales.SalesReturnDetails'), (N'sales.SalesReturns'),
 (N'sales.CustomerPayments'), (N'sales.SalesInvoiceDetails'), (N'sales.SalesInvoices'), (N'sales.DeliveryDetails'),
 (N'sales.Deliveries'), (N'sales.SalesOrderDetails'), (N'sales.SalesOrders'), (N'sales.SalesQuotationDetails'),
 (N'sales.SalesQuotations'), (N'sales.SalesPrices'), (N'sales.CustomerAddresses'), (N'sales.Customers'),
 (N'sales.Salespersons'), (N'sales.Products'), (N'sales.CustomerGroups'),
 (N'payroll.LoanTransactions'), (N'payroll.SalaryPayments'), (N'payroll.PayrollAuditTrail'), (N'payroll.PayrollDetails'),
 (N'payroll.Payrolls'), (N'payroll.BonusEntries'), (N'payroll.OvertimeEntries'), (N'payroll.EmployeeLoans'),
 (N'payroll.EmployeeSalaryStructures'), (N'payroll.Payslips'), (N'payroll.SalarySetup'), (N'payroll.TaxBenefits'),
 (N'payroll.PayrollPeriods'),
 (N'hr.Interviews'), (N'hr.Applicants'), (N'hr.JobPostings'), (N'hr.Appraisals'), (N'hr.Feedbacks'), (N'hr.KPIs'),
 (N'hr.LeaveRequests'), (N'hr.Attendance'), (N'hr.EmployeeDocuments'), (N'hr.EmployeePaymentInfo'), (N'hr.Employees'),
 (N'hr.Designations'), (N'hr.Departments'), (N'hr.Locations'), (N'hr.Holidays'),
 (N'Account.TransactionAdjustments'), (N'Account.TransactionDetails'), (N'Account.Transactions');

/* every table must exist */
DECLARE @missing NVARCHAR(2000);
SELECT @missing = STUFF((SELECT N', ' + r.TableName FROM @reset r WHERE OBJECT_ID(r.TableName, N'U') IS NULL
                         ORDER BY r.Seq FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'');
IF @missing IS NOT NULL
BEGIN
    RAISERROR(N'Expected table(s) not found: %s. Nothing was changed.', 16, 1, @missing);
    RETURN;
END

/* a table that is NOT reset must not reference a table that is reset (unknown dependency) */
DECLARE @unknown NVARCHAR(2000);
SELECT @unknown = STUFF((
    SELECT DISTINCT N', ' + OBJECT_SCHEMA_NAME(fk.parent_object_id) + N'.' + OBJECT_NAME(fk.parent_object_id)
                  + N' -> ' + OBJECT_SCHEMA_NAME(fk.referenced_object_id) + N'.' + OBJECT_NAME(fk.referenced_object_id)
    FROM sys.foreign_keys fk
    WHERE fk.referenced_object_id IN (SELECT OBJECT_ID(TableName) FROM @reset)
      AND fk.parent_object_id NOT IN (SELECT OBJECT_ID(TableName) FROM @reset)
    FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'');
IF @unknown IS NOT NULL
BEGIN
    RAISERROR(N'Unknown reference(s) to tables that would be emptied: %s. Review them first. Nothing was changed.', 16, 1, @unknown);
    RETURN;
END

/* ---------------------------------------------------------------- 1. reset */
BEGIN TRY
    BEGIN TRANSACTION;

    /* ---- sales (children first) */
    DELETE FROM sales.PaymentAllocations;       UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.PaymentAllocations';
    DELETE FROM sales.SalesCommissions;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesCommissions';
    DELETE FROM sales.SalesReturnDetails;       UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesReturnDetails';
    DELETE FROM sales.SalesReturns;             UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesReturns';
    DELETE FROM sales.CustomerPayments;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.CustomerPayments';
    DELETE FROM sales.SalesInvoiceDetails;      UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesInvoiceDetails';
    DELETE FROM sales.SalesInvoices;            UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesInvoices';
    DELETE FROM sales.DeliveryDetails;          UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.DeliveryDetails';
    DELETE FROM sales.Deliveries;               UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.Deliveries';
    -- quotations and orders reference each other (QuotationID / ConvertedOrderID): break the link first
    UPDATE sales.SalesQuotations SET ConvertedOrderID = NULL WHERE ConvertedOrderID IS NOT NULL;
    DELETE FROM sales.SalesOrderDetails;        UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesOrderDetails';
    DELETE FROM sales.SalesOrders;              UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesOrders';
    DELETE FROM sales.SalesQuotationDetails;    UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesQuotationDetails';
    DELETE FROM sales.SalesQuotations;          UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesQuotations';
    DELETE FROM sales.SalesPrices;              UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.SalesPrices';
    DELETE FROM sales.CustomerAddresses;        UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.CustomerAddresses';
    DELETE FROM sales.Customers;                UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.Customers';
    DELETE FROM sales.Salespersons;             UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.Salespersons';
    DELETE FROM sales.Products;                 UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.Products';
    DELETE FROM sales.CustomerGroups;           UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'sales.CustomerGroups';

    /* ---- payroll */
    DELETE FROM payroll.LoanTransactions;       UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.LoanTransactions';
    DELETE FROM payroll.SalaryPayments;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.SalaryPayments';
    DELETE FROM payroll.PayrollAuditTrail;      UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.PayrollAuditTrail';
    DELETE FROM payroll.PayrollDetails;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.PayrollDetails';
    DELETE FROM payroll.Payrolls;               UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.Payrolls';
    DELETE FROM payroll.BonusEntries;           UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.BonusEntries';
    DELETE FROM payroll.OvertimeEntries;        UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.OvertimeEntries';
    DELETE FROM payroll.EmployeeLoans;          UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.EmployeeLoans';
    DELETE FROM payroll.EmployeeSalaryStructures; UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.EmployeeSalaryStructures';
    DELETE FROM payroll.Payslips;               UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.Payslips';
    DELETE FROM payroll.SalarySetup;            UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.SalarySetup';
    DELETE FROM payroll.TaxBenefits;            UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.TaxBenefits';
    DELETE FROM payroll.PayrollPeriods;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'payroll.PayrollPeriods';

    /* ---- hr */
    DELETE FROM hr.Interviews;                  UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Interviews';
    DELETE FROM hr.Applicants;                  UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Applicants';
    DELETE FROM hr.JobPostings;                 UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.JobPostings';
    DELETE FROM hr.Appraisals;                  UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Appraisals';
    DELETE FROM hr.Feedbacks;                   UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Feedbacks';
    DELETE FROM hr.KPIs;                        UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.KPIs';
    DELETE FROM hr.LeaveRequests;               UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.LeaveRequests';
    DELETE FROM hr.Attendance;                  UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Attendance';
    DELETE FROM hr.EmployeeDocuments;           UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.EmployeeDocuments';
    DELETE FROM hr.EmployeePaymentInfo;         UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.EmployeePaymentInfo';
    DELETE FROM hr.Employees;                   UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Employees';
    DELETE FROM hr.Designations;                UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Designations';
    DELETE FROM hr.Departments;                 UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Departments';
    DELETE FROM hr.Locations;                   UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Locations';
    DELETE FROM hr.Holidays;                    UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'hr.Holidays';

    /* ---- journals (after every table that references Account.Transactions) */
    DELETE FROM Account.TransactionAdjustments; UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'Account.TransactionAdjustments';
    DELETE FROM Account.TransactionDetails;     UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'Account.TransactionDetails';
    DELETE FROM Account.Transactions;           UPDATE @reset SET RowsDeleted = @@ROWCOUNT WHERE TableName = N'Account.Transactions';

    /* ---- document numbering starts again at 1 (rows and prefixes are kept) */
    UPDATE sales.DocumentSequences SET NextNumber = 1;

    /* ---- identity counters: next row gets 1 (only tables whose identity was used before) */
    DECLARE @t SYSNAME, @sql NVARCHAR(400);
    DECLARE c CURSOR LOCAL FAST_FORWARD FOR
        SELECT r.TableName FROM @reset r
        JOIN sys.identity_columns ic ON ic.object_id = OBJECT_ID(r.TableName)
        WHERE ic.last_value IS NOT NULL
        ORDER BY r.Seq;
    OPEN c;
    FETCH NEXT FROM c INTO @t;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @sql = N'DBCC CHECKIDENT (''' + @t + N''', RESEED, 0) WITH NO_INFOMSGS;';
        EXEC sys.sp_executesql @sql;
        FETCH NEXT FROM c INTO @t;
    END
    CLOSE c; DEALLOCATE c;

    /* ---- verify: every reset table is empty */
    DECLARE @notEmpty NVARCHAR(MAX) = N'', @cnt BIGINT;
    DECLARE v CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @reset ORDER BY Seq;
    OPEN v;
    FETCH NEXT FROM v INTO @t;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @sql = N'SELECT @c = COUNT_BIG(*) FROM ' + @t + N';';
        EXEC sys.sp_executesql @sql, N'@c BIGINT OUTPUT', @c = @cnt OUTPUT;
        IF @cnt > 0 SET @notEmpty += @t + N' ';
        FETCH NEXT FROM v INTO @t;
    END
    CLOSE v; DEALLOCATE v;
    IF @notEmpty <> N''
    BEGIN
        SET @notEmpty = N'Reset incomplete, rows remain in: ' + @notEmpty + N'- the transaction is rolled back.';
        THROW 50071, @notEmpty, 1;
    END

    /* ---- record the reset in the append-only audit trail (insert only) */
    INSERT INTO security.AuditLogs (EventTime, UserId, UserName, RoleName, Module, Action, EntityName, RecordId, Description, IsSuccess)
    VALUES (SYSDATETIME(), NULL, LEFT(N'db-script: ' + SUSER_SNAME(), 256), NULL, N'Security', N'TestDataReset', N'Database', DB_NAME(),
            N'Script 07: HR, payroll, sales and journal test data deleted (' +
            CAST((SELECT SUM(ISNULL(RowsDeleted, 0)) FROM @reset) AS NVARCHAR(20)) + N' rows). Security, chart of accounts and posting setup preserved.', 1);

    COMMIT TRANSACTION;

    SELECT r.TableName, ISNULL(r.RowsDeleted, 0) AS RowsDeleted FROM @reset r ORDER BY r.Seq;
    PRINT N'Script 07 completed: test data reset in database [' + DB_NAME() + N']. Run script 08 to load the seed data.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT N'Script 07 FAILED - all changes were rolled back.';
    THROW;
END CATCH
GO
