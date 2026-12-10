# Database change scripts

Run these in **SQL Server Management Studio**, in this order, with your ERP database selected
(the original script names it `CRM`). Every script is idempotent: running it twice does no harm.
**Take a backup first.** The application code of this release needs scripts 01-04; deploy the code only after they ran.

| # | Script | What it does |
|---|--------|--------------|
| 1 | `01_Step1_Accounting_Transaction_Report_Fixes.sql` | `Account.TransactionAdjustments` (links reversals/corrections to the original journal), `Account.AccountMappings` (default posting accounts), amount check constraint on journal lines, and fixed reporting views (deleted lines / deleted or rejected journals no longer counted). |
| 2 | `02_Step1_Payroll_HR_Fixes.sql` | `payroll.Payrolls.TransactionId`, unique payroll per employee & period (removes empty duplicate headers first), new leave-request and attendance columns, unique attendance per employee & day. |
| 3 | `03_Step2_Sales_Module.sql` | New `[sales]` schema: customers, groups, addresses, products, price rules, salespersons, quotations, orders, deliveries, invoices, payments, allocations, returns / credit notes, commissions, plus the customer-ledger, balance and outstanding-invoice views. |
| 4 | `04_SalaryCycle_Audit_Roles.sql` | Salary payment cycle, audit log and roles: `security.AuditLogs` (append-only, UPDATE/DELETE blocked by trigger); roles HR, PayrollPreparer, PayrollReviewer, PayrollApprover, Accountant, Auditor; required account type per posting key; payroll workflow statuses (existing `Generated` becomes `Draft`, `Reviewed` becomes `PendingApproval`) and paid amount; partial / cancelled salary payments; loan approval / disbursement and the `payroll.LoanTransactions` ledger; `hr.EmployeePaymentInfo` (bank details); employee leaving date; attendance source / correction tracking. No business data is deleted. |
| 5 | `05_DataQuality_Review_ReadOnly.sql` | **Read-only report, changes nothing.** Lists test-like or mis-classified account types / heads / accounts (e.g. "Salaries Expense" under Revenue), normal-balance mismatches, code-prefix and duplicate-name problems, unset or wrong-type posting accounts, unbalanced journals, inconsistent payroll periods, suspicious payroll values, inconsistent employees, overlapping salary structures and loan balance differences. Use the result to decide corrections; nothing is changed automatically. |
| 6 | `06_Phase3_Roles_Review_ReadOnly.sql` | **Read-only report, changes nothing** (Phase 3 role-based security needs no database change). Lists users with more than one role and the role the sign-in now uses (least privileged), users per role, `User` and `HR` users whose access changes (decisions D1 / D3), users without a role, and journals pending approval with their creator / submitter (who can no longer approve them, D4). Use it to set one correct role per user on Security > User List before or after deploying Phase 3. |
| 7 | `07_Reset_Test_Data.sql` | **TEST DATABASE ONLY - never on the live database.** Deletes the HR, payroll, sales and journal business / test data in foreign-key order (one transaction, rollback on any error) and resets the identity counters and sales document numbers. Keeps all security data (users, roles, role assignments, permissions, sessions, audit log), the chart of accounts, Posting Setup, organizations / projects, salary components and leave types. Refuses to run on master / model / msdb / tempdb / CRM / ERP / ERPdb and only runs after `@ConfirmDatabase` is set to the current database name. Stops without changes if an unknown table references a table it would empty. |
| 8 | `08_Seed_Test_Data.sql` | **TEST DATABASE ONLY.** Run after script 07. Adds one test user per role (`seed.orgadmin`, `seed.hr`, `seed.preparer`, `seed.reviewer`, `seed.approver`, `seed.accountant`, `seed.accountant2`, `seed.auditor`, `seed.sales1`, `seed.sales2`; password = `@SeedPassword`) and a consistent data set: departments, employees with bank details, leave, attendance, recruitment, salary structures, payroll periods Oct 2026 - Jan 2027 in every workflow status with the real accrual / payment journals, loans with disbursement and installment ledger, manual journals in every status, customers, products, quotations, orders, deliveries, invoices, receipts, a credit note and a commission. Needs an active organization / project and a complete Posting Setup (checked). One transaction; the result is verified (balanced journals, payroll / loan / invoice totals) before commit. |

## After running the scripts

1. Open **Account > Posting Setup** and choose an account for every posting key.
   The screen now refuses an account of the wrong type (for example a Revenue account for Salary Payable).
   Payroll approval / salary payment and posting of Sales invoices, receipts and credit notes are blocked until the keys they use are set.
2. Make sure at least one active Organization and Project exist. Payroll journals use the first active project; Sales documents use the one selected on the document.
3. Assign the new roles to users (**Security > User List**). A user has one role. Payroll needs at least three different people:
   a preparer (generates / submits), a reviewer and an approver; salary payments are recorded by an Accountant.
   SuperAdmin / OrgAdmin can do every step, but the same person can still not review or approve a payroll they prepared or submitted.
4. Run script 05 and review its output with the accountant. Correct test or mis-classified accounts in the chart of accounts
   (an account that already has postings can not be moved to another account type: create the correct account and transfer the balance with a journal).
5. Record employees' bank / payment details and leaving dates on **HR > Employees > (name) salary profile**.
6. (Optional) Create Customer Groups, Products and Salespersons before entering sales documents.

If script 02 prints a `WARNING` about duplicate payrolls or attendance rows, review those rows, delete the wrong ones and run the script again so that the unique index gets created.
