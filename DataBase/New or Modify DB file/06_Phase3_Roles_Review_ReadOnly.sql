/* =====================================================================================
   SCRIPT 06 : Phase 3 role review  -  READ-ONLY (SELECT statements only)
   -------------------------------------------------------------------------------------
   Phase 3 (role-based security) needs NO database change. This script only reports the
   existing role data so that the impact of the new rules can be reviewed before / after the
   release. It changes nothing and can be run any number of times.

   1. Users with more than one role. From Phase 3 a user has one role: "Assign role" replaces
      the old role, and at sign-in the LEAST privileged role is used when older data still has
      several rows (Auditor < User < HR < PayrollPreparer < PayrollReviewer < PayrollApprover
      < Accountant < OrgAdmin < SuperAdmin). Such a user may therefore lose access they had
      before. Decide the correct role per user and set it on Security > User List
      (Assign role) - that removes the other rows and is audited. Nothing is removed here.
   2. Users per role.
   3. Users with the "User" role: from Phase 3 they only enter Sales documents (decision D1);
      accounting, journals, financial reports, HR and payroll are no longer available to them.
   4. HR users: they can no longer create / edit / delete payroll periods and salary
      components (decision D3); employees, salary structures, loans, overtime / bonus unchanged.
   5. Users without any role (they can sign in but every protected page is refused).
   6. Journals waiting for approval and who created / submitted them: from Phase 3 that user can
      not approve or reject the journal (decision D4); another approver is needed.
      A journal whose CreatedBy is empty (older data) can not be approved or rejected at all,
      because maker-checker can not be proven; review those rows manually.
   ===================================================================================== */
SET NOCOUNT ON;

/* 1. Users with more than one role, and the role the sign-in will use */
;WITH ur AS (
    SELECT u.UserId, u.UserName, r.RoleName,
           CASE LOWER(r.RoleName) WHEN 'auditor' THEN 1 WHEN 'user' THEN 2 WHEN 'hr' THEN 3 WHEN 'payrollpreparer' THEN 4
                WHEN 'payrollreviewer' THEN 5 WHEN 'payrollapprover' THEN 6 WHEN 'accountant' THEN 7 WHEN 'orgadmin' THEN 8
                WHEN 'superadmin' THEN 9 ELSE 0 END AS Priority
    FROM security.aspnet_Users u
    JOIN security.aspnet_UsersInRoles x ON x.UserId = u.UserId
    JOIN security.aspnet_Roles r ON r.RoleId = x.RoleId
)
SELECT 'Multiple roles' AS Finding, ur.UserName,
       STUFF((SELECT ', ' + u2.RoleName FROM ur u2 WHERE u2.UserId = ur.UserId ORDER BY u2.Priority, u2.RoleName FOR XML PATH('')), 1, 2, '') AS AllRoles,
       (SELECT TOP 1 u3.RoleName FROM ur u3 WHERE u3.UserId = ur.UserId ORDER BY u3.Priority, u3.RoleName) AS RoleUsedAtSignIn,
       m.IsApproved, m.IsLockedOut, m.LastLoginDate
FROM ur
LEFT JOIN security.aspnet_Membership m ON m.UserId = ur.UserId
GROUP BY ur.UserId, ur.UserName, m.IsApproved, m.IsLockedOut, m.LastLoginDate
HAVING COUNT(*) > 1
ORDER BY ur.UserName;

/* 2. Users per role */
SELECT 'Users per role' AS Finding, r.RoleName, COUNT(x.UserId) AS Users,
       SUM(CASE WHEN m.IsApproved = 1 AND m.IsLockedOut = 0 THEN 1 ELSE 0 END) AS ActiveUsers
FROM security.aspnet_Roles r
LEFT JOIN security.aspnet_UsersInRoles x ON x.RoleId = r.RoleId
LEFT JOIN security.aspnet_Membership m ON m.UserId = x.UserId
GROUP BY r.RoleName
ORDER BY r.RoleName;

/* 3. + 4. Users whose access changes with Phase 3 (User = D1, HR = D3) */
SELECT CASE WHEN LOWER(r.RoleName) = 'user' THEN 'D1: User role - Sales data entry only'
            ELSE 'D3: HR - no payroll period / component maintenance' END AS Finding,
       u.UserName, r.RoleName, m.IsApproved, m.LastLoginDate
FROM security.aspnet_Users u
JOIN security.aspnet_UsersInRoles x ON x.UserId = u.UserId
JOIN security.aspnet_Roles r ON r.RoleId = x.RoleId
LEFT JOIN security.aspnet_Membership m ON m.UserId = u.UserId
WHERE LOWER(r.RoleName) IN ('user', 'hr')
ORDER BY r.RoleName, u.UserName;

/* 5. Users without a role */
SELECT 'No role' AS Finding, u.UserName, m.IsApproved, m.LastLoginDate
FROM security.aspnet_Users u
LEFT JOIN security.aspnet_Membership m ON m.UserId = u.UserId
WHERE NOT EXISTS (SELECT 1 FROM security.aspnet_UsersInRoles x WHERE x.UserId = u.UserId)
ORDER BY u.UserName;

/* 6. Journals pending approval: the creator / submitter can not approve or reject them (D4) */
SELECT CASE WHEN t.CreatedBy IS NULL THEN 'Pending journal WITHOUT creator (blocked)' ELSE 'Pending journal (maker-checker)' END AS Finding, t.TransactionID, t.ReferenceNumber, t.TransactionDate,
       cu.UserName AS CreatedBy, su.UserName AS SubmittedBy, t.UpdatedDate AS SubmittedDate
FROM Account.Transactions t
LEFT JOIN security.aspnet_Users cu ON cu.UserId = t.CreatedBy
LEFT JOIN security.aspnet_Users su ON su.UserId = t.UpdatedBy
WHERE t.IsDeleted = 0 AND t.Status = 'PendingApproval'
ORDER BY t.TransactionDate, t.TransactionID;
