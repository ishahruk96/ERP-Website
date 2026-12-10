/* =====================================================================================
   SCRIPT 05 : Data quality review  -  READ-ONLY (SELECT statements only)
   -------------------------------------------------------------------------------------
   Run after script 04. It changes nothing. Each result set lists records that need a human
   decision (the client review findings: test data, wrong classifications, inconsistent codes,
   invalid payroll periods, suspicious salaries, inconsistent employees, wrong mappings).

   Decide per row, then correct through the application (preferred, it is audited) or with a
   reviewed script. Do NOT delete accounts or journals that have transactions; deactivate or
   re-classify them instead and fix wrong postings with reversal / correction journals.
   ===================================================================================== */
SET NOCOUNT ON;

/* 1. Account types that look like test data or whose normal balance contradicts the type */
SELECT 'Account type' AS Finding, t.AccountTypeID, t.TypeName, t.NormalBalance,
       CASE WHEN t.TypeName LIKE '%test%' OR t.TypeName LIKE '%demo%' OR t.TypeName LIKE '%sample%' OR t.TypeName LIKE '%dummy%' OR t.TypeName LIKE '%xyz%' OR t.TypeName LIKE '%abc%'
                 THEN 'Looks like test data'
            WHEN (t.TypeName LIKE '%Asset%' OR t.TypeName LIKE '%Expense%') AND t.NormalBalance <> 'D' THEN 'Asset / Expense must have normal balance D'
            WHEN (t.TypeName LIKE '%Liabilit%' OR t.TypeName LIKE '%Equity%' OR t.TypeName LIKE '%Capital%' OR t.TypeName LIKE '%Revenue%' OR t.TypeName LIKE '%Income%') AND t.NormalBalance <> 'C'
                 THEN 'Liability / Equity / Revenue must have normal balance C'
            WHEN NOT (t.TypeName LIKE '%Asset%' OR t.TypeName LIKE '%Expense%' OR t.TypeName LIKE '%Liabilit%' OR t.TypeName LIKE '%Equity%'
                      OR t.TypeName LIKE '%Capital%' OR t.TypeName LIKE '%Revenue%' OR t.TypeName LIKE '%Income%')
                 THEN 'Not one of Asset / Liability / Equity / Revenue / Expense (reports can not classify it)'
       END AS Issue,
       (SELECT COUNT(*) FROM Account.AccountHeads h WHERE h.AccountTypeID = t.AccountTypeID AND h.IsDeleted = 0) AS Heads
FROM Account.AccountTypes t
WHERE t.TypeName LIKE '%test%' OR t.TypeName LIKE '%demo%' OR t.TypeName LIKE '%sample%' OR t.TypeName LIKE '%dummy%' OR t.TypeName LIKE '%xyz%' OR t.TypeName LIKE '%abc%'
   OR ((t.TypeName LIKE '%Asset%' OR t.TypeName LIKE '%Expense%') AND t.NormalBalance <> 'D')
   OR ((t.TypeName LIKE '%Liabilit%' OR t.TypeName LIKE '%Equity%' OR t.TypeName LIKE '%Capital%' OR t.TypeName LIKE '%Revenue%' OR t.TypeName LIKE '%Income%') AND t.NormalBalance <> 'C')
   OR NOT (t.TypeName LIKE '%Asset%' OR t.TypeName LIKE '%Expense%' OR t.TypeName LIKE '%Liabilit%' OR t.TypeName LIKE '%Equity%'
           OR t.TypeName LIKE '%Capital%' OR t.TypeName LIKE '%Revenue%' OR t.TypeName LIKE '%Income%');

/* 2. Heads / accounts whose NAME contradicts their TYPE (e.g. Salaries Expense under Revenue,
      Accounts Payable under a test type, Owner's Capital under Liability) */
;WITH a AS (
    SELECT acc.AccountID, acc.AccountCode, acc.AccountName, h.HeadID, h.HeadName, t.TypeName, acc.IsActive,
           (SELECT COUNT(*) FROM Account.TransactionDetails d WHERE d.AccountID = acc.AccountID AND d.IsDeleted = 0) AS PostedLines,
           CASE
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%salar%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%wage%'
                    THEN CASE WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%payable%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%accrued%' THEN 'Liability' ELSE 'Expense' END
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%payable%' THEN 'Liability'
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%receivable%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%cash%'
                    OR (acc.AccountName + ' ' + h.HeadName) LIKE '%bank%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%loan to%'
                    OR (acc.AccountName + ' ' + h.HeadName) LIKE '%advance to%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%employee loan%' THEN 'Asset'
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%capital%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%retained earning%'
                    OR (acc.AccountName + ' ' + h.HeadName) LIKE '%owner%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%drawing%' THEN 'Equity'
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%revenue%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%sales%'
                    OR (acc.AccountName + ' ' + h.HeadName) LIKE '%income%' THEN 'Revenue'
               WHEN (acc.AccountName + ' ' + h.HeadName) LIKE '%expense%' OR (acc.AccountName + ' ' + h.HeadName) LIKE '%rent%'
                    OR (acc.AccountName + ' ' + h.HeadName) LIKE '%utilit%' THEN 'Expense'
           END AS ExpectedType
    FROM Account.Accounts acc
    INNER JOIN Account.AccountHeads h ON h.HeadID = acc.HeadID
    INNER JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
    WHERE acc.IsDeleted = 0
)
SELECT 'Account classification' AS Finding, AccountID, AccountCode, AccountName, HeadName, TypeName AS CurrentType, ExpectedType, PostedLines,
       CASE WHEN PostedLines > 0 THEN 'Has postings: re-classify the head/type and review reports; do not delete'
            ELSE 'No postings: can be re-classified or deactivated safely' END AS Advice
FROM a
WHERE ExpectedType IS NOT NULL AND TypeName NOT LIKE '%' + ExpectedType + '%'
  AND NOT (ExpectedType = 'Revenue' AND TypeName LIKE '%Income%')
  AND NOT (ExpectedType = 'Equity' AND TypeName LIKE '%Capital%')
ORDER BY ExpectedType, AccountCode;

/* 3. Test-looking heads / accounts */
SELECT 'Test-like head / account' AS Finding, acc.AccountID, acc.AccountCode, acc.AccountName, h.HeadName, t.TypeName,
       (SELECT COUNT(*) FROM Account.TransactionDetails d WHERE d.AccountID = acc.AccountID AND d.IsDeleted = 0) AS PostedLines
FROM Account.Accounts acc
INNER JOIN Account.AccountHeads h ON h.HeadID = acc.HeadID
INNER JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
WHERE acc.IsDeleted = 0
  AND (acc.AccountName + ' ' + h.HeadName + ' ' + t.TypeName LIKE '%test%' OR acc.AccountName + ' ' + h.HeadName LIKE '%demo%'
       OR acc.AccountName + ' ' + h.HeadName LIKE '%sample%' OR acc.AccountName + ' ' + h.HeadName LIKE '%dummy%' OR acc.AccountName LIKE '%asdf%');

/* 4. Inconsistent account codes: code prefix does not match type/head initials, or duplicated names */
SELECT 'Account code' AS Finding, acc.AccountID, acc.AccountCode, acc.AccountName, h.HeadName, t.TypeName,
       UPPER(LEFT(t.TypeName, 2)) + UPPER(LEFT(h.HeadName, 2)) + '-' AS ExpectedPrefix
FROM Account.Accounts acc
INNER JOIN Account.AccountHeads h ON h.HeadID = acc.HeadID
INNER JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
WHERE acc.IsDeleted = 0 AND acc.AccountCode NOT LIKE UPPER(LEFT(t.TypeName, 2)) + UPPER(LEFT(h.HeadName, 2)) + '-%';

SELECT 'Duplicate account name' AS Finding, AccountName, COUNT(*) AS Accounts, STRING_AGG(AccountCode, ', ') AS Codes
FROM Account.Accounts WHERE IsDeleted = 0 GROUP BY AccountName HAVING COUNT(*) > 1;

/* 5. Posting setup: unset mappings and mappings to an account of the wrong type */
SELECT 'Posting mapping' AS Finding, m.MappingKey, m.DisplayName, m.RequiredAccountType, a.AccountCode, a.AccountName, t.TypeName AS AccountType,
       CASE WHEN m.AccountID IS NULL THEN 'Not configured'
            WHEN a.IsDeleted = 1 OR a.IsActive = 0 THEN 'Mapped account is inactive / deleted'
            ELSE 'Account type does not match the required type' END AS Issue
FROM Account.AccountMappings m
LEFT JOIN Account.Accounts a ON a.AccountID = m.AccountID
LEFT JOIN Account.AccountHeads h ON h.HeadID = a.HeadID
LEFT JOIN Account.AccountTypes t ON t.AccountTypeID = h.AccountTypeID
WHERE m.IsActive = 1
  AND (m.AccountID IS NULL OR a.IsDeleted = 1 OR a.IsActive = 0
       OR NOT EXISTS (SELECT 1 FROM STRING_SPLIT(ISNULL(m.RequiredAccountType, ''), '|') s WHERE s.value <> '' AND t.TypeName LIKE '%' + s.value + '%'));

/* 6. Unbalanced journals (should be none) */
SELECT 'Unbalanced journal' AS Finding, t.TransactionID, t.ReferenceNumber, t.TransactionDate, t.Status,
       SUM(d.Debit) AS Debit, SUM(d.Credit) AS Credit
FROM Account.Transactions t INNER JOIN Account.TransactionDetails d ON d.TransactionID = t.TransactionID AND d.IsDeleted = 0
WHERE t.IsDeleted = 0
GROUP BY t.TransactionID, t.ReferenceNumber, t.TransactionDate, t.Status
HAVING SUM(d.Debit) <> SUM(d.Credit);

/* 7. Payroll periods whose label does not match the dates, too long, or overlapping */
SELECT 'Payroll period' AS Finding, p.PeriodId, p.Name, p.StartDate, p.EndDate, p.Status,
       DATEDIFF(DAY, p.StartDate, p.EndDate) + 1 AS Days,
       CASE WHEN p.EndDate < p.StartDate THEN 'End date before start date'
            WHEN DATEDIFF(DAY, p.StartDate, p.EndDate) + 1 > 31 THEN 'Longer than one month'
            WHEN p.Name NOT LIKE '%' + DATENAME(MONTH, p.StartDate) + '%' OR p.Name NOT LIKE '%' + CAST(YEAR(p.StartDate) AS VARCHAR(4)) + '%'
                 THEN 'Label does not match the dates (expected ' + DATENAME(MONTH, p.StartDate) + ' ' + CAST(YEAR(p.StartDate) AS VARCHAR(4)) + ')'
            ELSE 'Overlaps another period' END AS Issue,
       (SELECT COUNT(*) FROM payroll.Payrolls x WHERE x.PeriodId = p.PeriodId) AS Payrolls
FROM payroll.PayrollPeriods p
WHERE p.EndDate < p.StartDate
   OR DATEDIFF(DAY, p.StartDate, p.EndDate) + 1 > 31
   OR p.Name NOT LIKE '%' + DATENAME(MONTH, p.StartDate) + '%' OR p.Name NOT LIKE '%' + CAST(YEAR(p.StartDate) AS VARCHAR(4)) + '%'
   OR EXISTS (SELECT 1 FROM payroll.PayrollPeriods o WHERE o.PeriodId <> p.PeriodId AND o.StartDate <= p.EndDate AND o.EndDate >= p.StartDate);

/* 8. Suspicious payroll values: gross far from the salary structure, negative / zero net, bad arithmetic */
;WITH s AS (
    SELECT p.PayrollId, p.EmployeeId, p.PeriodId, p.GrossSalary, p.TotalDeduction, p.NetSalary, p.Status,
           ISNULL((SELECT SUM(es.Amount) FROM payroll.EmployeeSalaryStructures es
                   INNER JOIN payroll.SalaryComponents c ON c.ComponentId = es.ComponentId AND c.ComponentType = 'Earning'
                   INNER JOIN payroll.PayrollPeriods pp ON pp.PeriodId = p.PeriodId
                   WHERE es.EmployeeId = p.EmployeeId AND es.IsActive = 1 AND es.EffectiveFrom <= pp.EndDate
                     AND (es.EffectiveTo IS NULL OR es.EffectiveTo >= pp.EndDate)), 0) AS StructureEarnings
    FROM payroll.Payrolls p
)
SELECT 'Payroll value' AS Finding, s.PayrollId, e.EmployeeCode, ISNULL(e.FirstName, '') + ' ' + ISNULL(e.LastName, '') AS Employee,
       pp.Name AS Period, s.GrossSalary, s.TotalDeduction, s.NetSalary, s.StructureEarnings, s.Status,
       CASE WHEN s.GrossSalary - s.TotalDeduction <> s.NetSalary THEN 'Gross - deductions <> net'
            WHEN s.NetSalary <= 0 THEN 'Net salary is zero or negative'
            WHEN s.StructureEarnings = 0 THEN 'Employee has no salary structure for the period'
            WHEN s.GrossSalary < s.StructureEarnings * 0.5 THEN 'Gross is less than half of the salary structure'
            WHEN s.GrossSalary > s.StructureEarnings * 2 THEN 'Gross is more than double the salary structure' END AS Issue
FROM s
INNER JOIN hr.Employees e ON e.EmployeeID = s.EmployeeId
INNER JOIN payroll.PayrollPeriods pp ON pp.PeriodId = s.PeriodId
WHERE s.GrossSalary - s.TotalDeduction <> s.NetSalary OR s.NetSalary <= 0 OR s.StructureEarnings = 0
   OR s.GrossSalary < s.StructureEarnings * 0.5 OR s.GrossSalary > s.StructureEarnings * 2;

/* 9. Inconsistent employee records */
SELECT 'Employee' AS Finding, e.EmployeeID, e.EmployeeCode, e.FirstName, e.LastName, e.IsActive, e.HireDate, e.TerminationDate,
       CASE WHEN e.EmployeeCode IS NULL OR LTRIM(e.EmployeeCode) = '' THEN 'Missing employee code'
            WHEN e.FirstName IS NULL OR LTRIM(e.FirstName) = '' THEN 'Missing first name'
            WHEN e.IsActive IS NULL THEN 'Active flag is NULL'
            WHEN e.HireDate IS NULL THEN 'Missing joining date'
            WHEN e.DepartmentID IS NULL THEN 'No department'
            WHEN e.TerminationDate IS NOT NULL AND e.IsActive = 1 THEN 'Terminated but still active'
            WHEN NOT EXISTS (SELECT 1 FROM payroll.EmployeeSalaryStructures s WHERE s.EmployeeId = e.EmployeeID AND s.IsActive = 1) THEN 'No salary structure' END AS Issue
FROM hr.Employees e
WHERE e.EmployeeCode IS NULL OR LTRIM(e.EmployeeCode) = '' OR e.FirstName IS NULL OR LTRIM(e.FirstName) = '' OR e.IsActive IS NULL
   OR e.HireDate IS NULL OR e.DepartmentID IS NULL OR (e.TerminationDate IS NOT NULL AND e.IsActive = 1)
   OR NOT EXISTS (SELECT 1 FROM payroll.EmployeeSalaryStructures s WHERE s.EmployeeId = e.EmployeeID AND s.IsActive = 1);

/* 10. Salary structures with overlapping effective ranges for the same component (double counting) */
SELECT 'Salary structure overlap' AS Finding, a.EmployeeId, a.ComponentId, c.Name AS Component, a.Id AS RowA, b.Id AS RowB,
       a.EffectiveFrom AS FromA, a.EffectiveTo AS ToA, b.EffectiveFrom AS FromB, b.EffectiveTo AS ToB
FROM payroll.EmployeeSalaryStructures a
INNER JOIN payroll.EmployeeSalaryStructures b ON b.EmployeeId = a.EmployeeId AND b.ComponentId = a.ComponentId AND b.Id > a.Id
INNER JOIN payroll.SalaryComponents c ON c.ComponentId = a.ComponentId
WHERE a.IsActive = 1 AND b.IsActive = 1
  AND a.EffectiveFrom <= ISNULL(b.EffectiveTo, '9999-12-31') AND b.EffectiveFrom <= ISNULL(a.EffectiveTo, '9999-12-31');

/* 11. Loans: remaining balance inconsistent with recorded installments */
SELECT 'Employee loan' AS Finding, l.LoanId, l.EmployeeId, l.PrincipalAmount, l.MonthlyInstallment, l.RemainingBalance, l.Status,
       ISNULL((SELECT SUM(Amount) FROM payroll.LoanTransactions t WHERE t.LoanId = l.LoanId AND t.TransactionType = 'Installment'), 0) AS RecoveredPerLedger,
       CASE WHEN l.MonthlyInstallment <= 0 THEN 'Installment is zero'
            WHEN l.MonthlyInstallment > l.PrincipalAmount THEN 'Installment larger than principal'
            WHEN l.RemainingBalance < 0 OR l.RemainingBalance > l.PrincipalAmount THEN 'Remaining balance out of range'
            ELSE 'Principal - recovered <> remaining balance' END AS Issue
FROM payroll.EmployeeLoans l
WHERE l.MonthlyInstallment <= 0 OR l.MonthlyInstallment > l.PrincipalAmount OR l.RemainingBalance < 0 OR l.RemainingBalance > l.PrincipalAmount
   OR l.PrincipalAmount - ISNULL((SELECT SUM(Amount) FROM payroll.LoanTransactions t WHERE t.LoanId = l.LoanId AND t.TransactionType = 'Installment'), 0) <> l.RemainingBalance;

PRINT 'Data quality review finished (read-only).';
