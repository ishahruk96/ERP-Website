using System;
using System.Collections.Generic;

namespace ERP.Common.Models
{
    /// <summary>
    /// Payroll workflow:  Draft -> PendingReview -> PendingApproval -> Approved -> PartiallyPaid -> Paid
    ///                    PendingReview / PendingApproval -> Rejected -> (regenerate / resubmit)
    /// Generation never sets Paid; only recorded salary payments do.
    /// </summary>
    public static class PayrollStatuses
    {
        public const string Draft = "Draft";
        public const string PendingReview = "PendingReview";
        public const string PendingApproval = "PendingApproval";
        public const string Approved = "Approved";
        public const string PartiallyPaid = "PartiallyPaid";
        public const string Paid = "Paid";
        public const string Rejected = "Rejected";

        /// <summary>Not posted to accounting yet: may be regenerated.</summary>
        public static readonly string[] Unposted = { Draft, PendingReview, PendingApproval, Rejected };
        /// <summary>Posted (approved): salary payable exists.</summary>
        public static readonly string[] Posted = { Approved, PartiallyPaid, Paid };

        public static string Label(string status)
        {
            switch (status)
            {
                case PendingReview: return "Pending Review";
                case PendingApproval: return "Pending Approval";
                case PartiallyPaid: return "Partially Paid";
                default: return status;
            }
        }
    }

    public static class LoanStatuses
    {
        public const string Pending = "Pending";      // requested, awaiting approval
        public const string Active = "Active";        // approved / disbursed, installments are deducted
        public const string Closed = "Closed";        // fully recovered
        public const string Rejected = "Rejected";
        public const string Cancelled = "Cancelled";
    }

    /// <summary>Loan ledger row (payroll.LoanTransactions).</summary>
    public class LoanTransaction
    {
        public int LoanTransactionID { get; set; }
        public int LoanId { get; set; }
        public int? PayrollId { get; set; }
        public string TransactionType { get; set; }   // Disbursement | Installment | Adjustment
        public decimal Amount { get; set; }
        public DateTime TransactionDate { get; set; }
        public decimal BalanceAfter { get; set; }
        public long? AccountingTransactionId { get; set; }
        public string Remarks { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }

        public string PeriodName { get; set; }
        public string JournalReference { get; set; }
    }

    /// <summary>Expected remaining installments of a loan.</summary>
    public class LoanScheduleRow
    {
        public int InstallmentNo { get; set; }
        public DateTime DueMonth { get; set; }
        public decimal Installment { get; set; }
        public decimal BalanceAfter { get; set; }
    }

    /// <summary>Employee bank / wallet details (hr.EmployeePaymentInfo).</summary>
    public class EmployeePaymentInfo
    {
        public int EmployeeID { get; set; }
        public string PaymentMethod { get; set; } = "Bank";   // Bank | Cash | MobileBanking | Cheque
        public string BankName { get; set; }
        public string BranchName { get; set; }
        public string AccountName { get; set; }
        public string AccountNumber { get; set; }
        public string RoutingNumber { get; set; }
        public string MobileWalletProvider { get; set; }
        public string MobileWalletNumber { get; set; }
        public string TaxIdentificationNo { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }
    }

    /// <summary>Employee-wise payroll and payment status (payroll + HR screens and reports).</summary>
    public class PayrollPaymentStatusRow
    {
        public int PayrollId { get; set; }
        public int PeriodId { get; set; }
        public string PeriodName { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeCode { get; set; }
        public string EmployeeName { get; set; }
        public string DepartmentName { get; set; }
        public decimal GrossSalary { get; set; }
        public decimal TotalDeduction { get; set; }
        public decimal NetSalary { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get { return NetSalary - PaidAmount; } }
        public string Status { get; set; }
        public string StatusLabel { get { return PayrollStatuses.Label(Status); } }
        public DateTime? LastPaymentDate { get; set; }
        public string LastPaymentMethod { get; set; }
        public int PaymentCount { get; set; }
    }

    public class PayrollStatusFilter
    {
        public int? PeriodId { get; set; }
        public int? EmployeeId { get; set; }
        public int? DepartmentId { get; set; }
        public string Status { get; set; }          // payroll status, or 'Unpaid' (= Approved + PartiallyPaid)
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    /// <summary>A problem found before approval (exception report).</summary>
    public class PayrollException
    {
        public int? PayrollId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeCode { get; set; }
        public string EmployeeName { get; set; }
        public string Severity { get; set; }        // Error (blocks approval) | Warning (review)
        public string Code { get; set; }
        public string Message { get; set; }
    }

    /// <summary>Salary payment with employee / payroll context (payment history).</summary>
    public class SalaryPaymentRow
    {
        public int PaymentId { get; set; }
        public int PayrollId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeCode { get; set; }
        public string EmployeeName { get; set; }
        public string PeriodName { get; set; }
        public DateTime PaymentDate { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; }
        public string PaymentReference { get; set; }
        public string Status { get; set; }
        public int? PaymentAccountID { get; set; }
        public string PaymentAccountName { get; set; }
        public long? TransactionId { get; set; }
        public string JournalReference { get; set; }
        public string BatchReference { get; set; }
        public DateTime? CancelledOn { get; set; }
        public string CancelReason { get; set; }
        public DateTime? CreatedDate { get; set; }
    }

    /// <summary>One payment line of a bulk payment.</summary>
    public class BulkSalaryPaymentItem
    {
        public int PayrollId { get; set; }
        /// <summary>Amount to pay; null = the full remaining amount.</summary>
        public decimal? Amount { get; set; }
    }

    public class BulkSalaryPaymentRequest
    {
        public int PeriodId { get; set; }
        public List<BulkSalaryPaymentItem> Items { get; set; } = new List<BulkSalaryPaymentItem>();
        public string PaymentMethod { get; set; }
        public DateTime PaymentDate { get; set; }
        public int? PaymentAccountID { get; set; }
        public string PaymentReference { get; set; }
    }

    /// <summary>Generic name / value row for reports.</summary>
    public class PayrollReportRow
    {
        public string GroupKey { get; set; }
        public string GroupName { get; set; }
        public int Employees { get; set; }
        public decimal Gross { get; set; }
        public decimal Deductions { get; set; }
        public decimal Net { get; set; }
        public decimal Paid { get; set; }
        public decimal Remaining { get { return Net - Paid; } }
    }

    /// <summary>Line of the salary-related ledger (expense / payable / payment accounts).</summary>
    public class SalaryLedgerRow
    {
        public long TransactionID { get; set; }
        public DateTime TransactionDate { get; set; }
        public string ReferenceNumber { get; set; }
        public string Description { get; set; }
        public string MappingKey { get; set; }
        public string AccountCode { get; set; }
        public string AccountName { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }
}
