using System;
using System.Linq;

namespace ERP.Common.Security
{
    /// <summary>
    /// Application roles (rows in security.aspnet_Roles, seeded by script 04) and the role groups used
    /// for server-side authorization. Attribute arguments must be constants, so groups are comma lists.
    ///
    ///   SuperAdmin       full access
    ///   HR               employees, leave, attendance, salary structures, employee payment information
    ///   PayrollPreparer  periods, payroll generation / regeneration, overtime, bonus, loan requests
    ///   PayrollReviewer  reviews prepared payroll
    ///   PayrollApprover  approves payroll and employee loans (posts the payroll journal)
    ///   Accountant       accounting, journals, posting setup, salary and loan payments
    ///   Auditor          read-only everywhere, including audit logs (cannot submit any change)
    /// Separation of duties (preparer != reviewer != approver) is enforced in PayrollService.
    /// </summary>
    public static class ErpRoles
    {
        public const string SuperAdmin = "SuperAdmin";
        public const string HR = "HR";
        public const string PayrollPreparer = "PayrollPreparer";
        public const string PayrollReviewer = "PayrollReviewer";
        public const string PayrollApprover = "PayrollApprover";
        public const string Accountant = "Accountant";
        public const string Auditor = "Auditor";
        /// <summary>Existing organisation administrator role (already used by User Management); treated like SuperAdmin for business modules.</summary>
        public const string OrgAdmin = "OrgAdmin";
        /// <summary>Existing general business user (RoleName.User): limited Sales data entry only (decision D1) -
        /// no accounting, journals, financial reports, HR, payroll, audit or administration.</summary>
        public const string User = "User";

        // ---- role groups -------------------------------------------------------------------
        /// <summary>Maintain employees, leave, attendance, holidays.</summary>
        public const string HRManage = "SuperAdmin,OrgAdmin,HR";
        /// <summary>See employee master data (needed by payroll staff to select employees).</summary>
        public const string HRView = "SuperAdmin,OrgAdmin,HR,PayrollPreparer,PayrollReviewer,PayrollApprover,Accountant,Auditor";
        /// <summary>Change salary structures and employee bank / payment information.</summary>
        public const string SalaryManage = "SuperAdmin,OrgAdmin,HR";
        /// <summary>See salary, payroll and payment information.</summary>
        public const string SalaryView = "SuperAdmin,OrgAdmin,HR,PayrollPreparer,PayrollReviewer,PayrollApprover,Accountant,Auditor";
        public const string PayrollPrepare = "SuperAdmin,OrgAdmin,PayrollPreparer";
        public const string PayrollReview = "SuperAdmin,OrgAdmin,PayrollReviewer";
        public const string PayrollApprove = "SuperAdmin,OrgAdmin,PayrollApprover";
        /// <summary>Record / cancel salary and loan payments (separate from approval).</summary>
        public const string PayrollPay = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Change default posting accounts (account mapping).</summary>
        public const string PostingSetup = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Approve / reject manual journals.</summary>
        public const string JournalApprove = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Audit logs are read-only for everyone; only SuperAdmin and Auditor can read them.</summary>
        public const string AuditView = "SuperAdmin,Auditor";
        /// <summary>Create / edit / delete payroll periods and salary components (decision D3: HR removed).</summary>
        public const string PayrollSetup = "SuperAdmin,OrgAdmin,PayrollPreparer";
        /// <summary>Overtime and bonus entries (unchanged: HR keeps the access it already had).</summary>
        public const string PayrollEntries = "SuperAdmin,OrgAdmin,HR,PayrollPreparer";
        /// <summary>Reject a payroll that is pending review or approval.</summary>
        public const string PayrollReject = "SuperAdmin,OrgAdmin,PayrollReviewer,PayrollApprover";
        /// <summary>Record loan / advance requests.</summary>
        public const string LoanManage = "SuperAdmin,OrgAdmin,HR,PayrollPreparer";

        // ---- accounting / transactions / reports / sales / dashboard (Phase 3, D1 / D2) -----------
        /// <summary>See chart of accounts, organizations, projects, posting setup, journals and finance figures.</summary>
        public const string AccountingView = "SuperAdmin,OrgAdmin,Accountant,Auditor";
        /// <summary>Create / change / delete chart of accounts, organizations and projects; reverse / correct journals.</summary>
        public const string AccountingManage = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Journal data entry: create, edit, delete (draft), submit, bulk import.</summary>
        public const string TransactionEntry = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Dashboard finance / journal figures.</summary>
        public const string DashboardFinance = AccountingView;
        /// <summary>Financial reports (income statement, balance sheet, cash flow, trial balance, ledger, journals, AR aging).</summary>
        public const string FinancialReports = AccountingView;

        /// <summary>Sales pages, customers, products, prices and sales documents (read).</summary>
        public const string SalesView = "SuperAdmin,OrgAdmin,Accountant,Auditor,User";
        /// <summary>Sales data entry: save customers, quotations, orders, draft invoices / credit notes; send a quotation,
        /// convert it to an order, confirm an order (decision D1, see SalesActionRules).</summary>
        public const string SalesEntry = "SuperAdmin,OrgAdmin,Accountant,User";
        /// <summary>Everything that posts to the ledger, takes money or changes master data / prices / commissions.</summary>
        public const string SalesManage = "SuperAdmin,OrgAdmin,Accountant";
        /// <summary>Sales dashboard, payments, commissions, statements, aging and summaries (financial figures).</summary>
        public const string SalesFinance = "SuperAdmin,OrgAdmin,Accountant,Auditor";

        /// <summary>Full employee bank account / wallet numbers (decision D6); every other role sees them masked.</summary>
        public const string BankAccountFull = "SuperAdmin,HR,Accountant";
        /// <summary>Role administration.</summary>
        public const string UserAdmins = "SuperAdmin,OrgAdmin";

        /// <summary>
        /// Login role when a user (from older data) has more than one role: the least privileged one wins,
        /// so a second role can never silently raise a user's rights. Lower number = chosen first.
        /// </summary>
        public static readonly string[] LoginPriority = { Auditor, User, HR, PayrollPreparer, PayrollReviewer, PayrollApprover, Accountant, OrgAdmin, SuperAdmin };

        public static bool IsSuperAdmin(string roleName)
        {
            return string.Equals(roleName, SuperAdmin, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsInGroup(string roleName, string group)
        {
            if (string.IsNullOrWhiteSpace(roleName) || string.IsNullOrWhiteSpace(group)) return false;
            return group.Split(',').Any(r => string.Equals(r.Trim(), roleName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Masks all but the last 4 characters ("********1234").</summary>
        public static string MaskAccountNumber(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= 4 ? new string('*', value.Length) : new string('*', value.Length - 4) + value.Substring(value.Length - 4);
        }

        public static bool IsReadOnly(string roleName)
        {
            return string.Equals(roleName, Auditor, StringComparison.OrdinalIgnoreCase);
        }
    }
}
