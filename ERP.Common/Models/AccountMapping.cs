using System;
using System.Collections.Generic;

namespace ERP.Common.Models
{
    /// <summary>
    /// Default posting account used by modules that create journals automatically
    /// (Account.AccountMappings). Example: SALES_RECEIVABLE -> "Accounts Receivable".
    /// </summary>
    public class AccountMapping
    {
        public int MappingID { get; set; }
        public string MappingKey { get; set; }
        public string ModuleName { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public int? AccountID { get; set; }
        public bool IsActive { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        // display
        public string AccountName { get; set; }
        public string AccountCode { get; set; }

        // Added by script 04: account type(s) the mapped account must have, e.g. 'Expense' or 'Expense|Revenue'
        public string RequiredAccountType { get; set; }
        // display: type of the mapped account and whether it is usable
        public string AccountTypeName { get; set; }
        public bool AccountIsActive { get; set; }

        /// <summary>Empty when the mapping can be used for posting, otherwise the reason it can not.</summary>
        public string ValidationMessage
        {
            get
            {
                if (!AccountID.HasValue) return "Not configured";
                if (!AccountIsActive) return "Mapped account is inactive or deleted";
                if (!AccountTypeMatches(RequiredAccountType, AccountTypeName))
                    return $"Account type is '{AccountTypeName}', required: {RequiredAccountType.Replace("|", " or ")}";
                return null;
            }
        }

        /// <summary>True when <paramref name="accountType"/> is one of the '|' separated required types (or nothing is required).</summary>
        public static bool AccountTypeMatches(string requiredAccountType, string accountType)
        {
            if (string.IsNullOrWhiteSpace(requiredAccountType)) return true;
            if (string.IsNullOrWhiteSpace(accountType)) return false;
            foreach (var t in requiredAccountType.Split('|'))
                if (t.Trim().Length > 0 && accountType.IndexOf(t.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }
    }

    /// <summary>Active account with its type (account pickers that must respect a posting key's required type).</summary>
    public class AccountOption
    {
        public int AccountID { get; set; }
        public string AccountCode { get; set; }
        public string AccountName { get; set; }
        public string TypeName { get; set; }
        public string HeadName { get; set; }
    }

    /// <summary>Well-known mapping keys (seeded by script 01).</summary>
    public static class PostingKeys
    {
        public const string PayrollSalaryExpense = "PAYROLL_SALARY_EXPENSE";
        public const string PayrollSalaryPayable = "PAYROLL_SALARY_PAYABLE";
        public const string PayrollDeductionPayable = "PAYROLL_DEDUCTION_PAYABLE";
        public const string PayrollEmployeeLoan = "PAYROLL_EMPLOYEE_LOAN";
        public const string PayrollPaymentAccount = "PAYROLL_PAYMENT_ACCOUNT";

        public const string SalesReceivable = "SALES_RECEIVABLE";
        public const string SalesRevenue = "SALES_REVENUE";
        public const string SalesTaxOutput = "SALES_TAX_OUTPUT";
        public const string SalesDiscount = "SALES_DISCOUNT";
        public const string SalesReturns = "SALES_RETURNS";
        public const string SalesFreight = "SALES_FREIGHT";
        public const string SalesDepositAccount = "SALES_DEPOSIT_ACCOUNT";
    }

    /// <summary>One line of an automatic journal before it is converted to a TransactionDetail.</summary>
    public class JournalLine
    {
        public int AccountID { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }

        public JournalLine() { }
        public JournalLine(int accountId, decimal debit, decimal credit)
        {
            AccountID = accountId;
            Debit = debit;
            Credit = credit;
        }
    }

    /// <summary>An automatic journal built by a module (payroll, sales ...).</summary>
    public class JournalPostingRequest
    {
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string ReferenceNumber { get; set; }
        public string Description { get; set; }
        public Guid? CreatedBy { get; set; }
        public List<JournalLine> Lines { get; set; } = new List<JournalLine>();
    }
}
