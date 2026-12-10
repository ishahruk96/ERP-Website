using System;
using System.Collections.Generic;

namespace ERP.Common.Models.Sales
{
    public static class SalesDocumentTypes
    {
        public const string Customer = "Customer";
        public const string Product = "Product";
        public const string Quotation = "Quotation";
        public const string SalesOrder = "SalesOrder";
        public const string Delivery = "Delivery";
        public const string Invoice = "Invoice";
        public const string Payment = "Payment";
        public const string SalesReturn = "SalesReturn";
    }

    #region Common bases

    /// <summary>Header fields shared by quotation, order, invoice and return.</summary>
    public abstract class SalesDocumentHeader
    {
        public int CustomerID { get; set; }
        public int? SalespersonID { get; set; }
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public string Status { get; set; } = "Draft";
        public decimal SubTotal { get; set; }              // sum(quantity * unit price)
        public decimal LineDiscountAmount { get; set; }    // sum of line discounts
        public decimal HeaderDiscountAmount { get; set; }  // document level discount
        public decimal TaxAmount { get; set; }
        public decimal ShippingCharge { get; set; }
        public decimal TotalAmount { get; set; }
        public string Notes { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        // display
        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public string SalespersonName { get; set; }
        public string OrganizationName { get; set; }
        public string ProjectName { get; set; }

        /// <summary>Amount excluding tax and shipping (net sales).</summary>
        public decimal NetAmount { get { return SubTotal - LineDiscountAmount - HeaderDiscountAmount; } }
    }

    /// <summary>Line fields shared by quotation, order, invoice and return lines.</summary>
    public abstract class SalesDocumentLine
    {
        public int LineNumber { get; set; }
        public int ProductID { get; set; }
        public string Description { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal LineTotal { get; set; }

        // display
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string UnitOfMeasure { get; set; }

        public decimal GrossAmount { get { return Math.Round(Quantity * UnitPrice, 2); } }
        public decimal NetAmount { get { return GrossAmount - DiscountAmount; } }
    }

    #endregion

    #region Quotation

    public class SalesQuotation : SalesDocumentHeader
    {
        public int QuotationID { get; set; }
        public string QuotationNumber { get; set; }
        public DateTime QuotationDate { get; set; }
        public DateTime? ValidUntil { get; set; }
        public int? ConvertedOrderID { get; set; }
        public string Terms { get; set; }
        public bool IsDeleted { get; set; }

        public string ConvertedOrderNumber { get; set; }
        public bool IsExpired { get { return ValidUntil.HasValue && ValidUntil.Value.Date < DateTime.Today && (Status == "Draft" || Status == "Sent"); } }

        public List<SalesQuotationLine> Lines { get; set; } = new List<SalesQuotationLine>();
    }

    public class SalesQuotationLine : SalesDocumentLine
    {
        public int QuotationDetailID { get; set; }
        public int QuotationID { get; set; }
    }

    #endregion

    #region Sales order

    public class SalesOrder : SalesDocumentHeader
    {
        public int SalesOrderID { get; set; }
        public string OrderNumber { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public int? QuotationID { get; set; }
        public string CustomerPONumber { get; set; }
        public int? ShippingAddressID { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? ConfirmedDate { get; set; }
        public Guid? ConfirmedBy { get; set; }

        // display / computed in SQL
        public string QuotationNumber { get; set; }
        public string DeliveryStatus { get; set; }   // NotDelivered | Partial | Delivered
        public string InvoiceStatus { get; set; }    // NotInvoiced | Partial | Invoiced

        public List<SalesOrderLine> Lines { get; set; } = new List<SalesOrderLine>();
    }

    public class SalesOrderLine : SalesDocumentLine
    {
        public int SalesOrderDetailID { get; set; }
        public int SalesOrderID { get; set; }
        public decimal DeliveredQuantity { get; set; }
        public decimal InvoicedQuantity { get; set; }

        public decimal RemainingToDeliver { get { return Quantity - DeliveredQuantity; } }
        public decimal RemainingToInvoice { get { return Quantity - InvoicedQuantity; } }
    }

    #endregion

    #region Delivery

    public class Delivery
    {
        public int DeliveryID { get; set; }
        public string DeliveryNumber { get; set; }
        public DateTime DeliveryDate { get; set; }
        public int SalesOrderID { get; set; }
        public int CustomerID { get; set; }
        public string ShippingAddress { get; set; }
        public string CarrierName { get; set; }
        public string VehicleNumber { get; set; }
        public string TrackingNumber { get; set; }
        public string Status { get; set; } = "Delivered";
        public string Notes { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        public string OrderNumber { get; set; }
        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public decimal TotalQuantity { get; set; }

        public List<DeliveryLine> Lines { get; set; } = new List<DeliveryLine>();
    }

    public class DeliveryLine
    {
        public int DeliveryDetailID { get; set; }
        public int DeliveryID { get; set; }
        public int SalesOrderDetailID { get; set; }
        public int ProductID { get; set; }
        public decimal Quantity { get; set; }

        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string UnitOfMeasure { get; set; }
        public decimal OrderedQuantity { get; set; }
    }

    #endregion

    #region Invoice

    public class SalesInvoice : SalesDocumentHeader
    {
        public int InvoiceID { get; set; }
        public string InvoiceNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public DateTime DueDate { get; set; }
        public int? SalesOrderID { get; set; }
        public string CustomerPONumber { get; set; }
        public string BillingAddress { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal CreditedAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public long? TransactionID { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? PostedDate { get; set; }
        public Guid? PostedBy { get; set; }
        public DateTime? CancelledDate { get; set; }
        public Guid? CancelledBy { get; set; }
        public string CancelReason { get; set; }

        public string OrderNumber { get; set; }
        public string JournalReference { get; set; }
        public bool IsOverdue { get { return BalanceDue > 0 && DueDate.Date < DateTime.Today && (Status == "Posted" || Status == "PartiallyPaid"); } }

        public List<SalesInvoiceLine> Lines { get; set; } = new List<SalesInvoiceLine>();
        public List<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
    }

    public class SalesInvoiceLine : SalesDocumentLine
    {
        public int InvoiceDetailID { get; set; }
        public int InvoiceID { get; set; }
        public int? SalesOrderDetailID { get; set; }
        public int? RevenueAccountID { get; set; }

        public decimal ReturnedQuantity { get; set; }
    }

    #endregion

    #region Payment / allocation

    public class CustomerPayment
    {
        public int PaymentID { get; set; }
        public string PaymentNumber { get; set; }
        public DateTime PaymentDate { get; set; }
        public int CustomerID { get; set; }
        public decimal Amount { get; set; }
        public decimal AllocatedAmount { get; set; }
        public decimal UnallocatedAmount { get; set; }
        public string PaymentMethod { get; set; } = "Cash";   // Cash, Bank, Cheque, Card, MobileBanking
        public int DepositAccountID { get; set; }
        public string ReferenceNumber { get; set; }
        public string ChequeNumber { get; set; }
        public DateTime? ChequeDate { get; set; }
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public string Status { get; set; } = "Posted";
        public long? TransactionID { get; set; }
        public string Notes { get; set; }
        public DateTime? CancelledDate { get; set; }
        public Guid? CancelledBy { get; set; }
        public string CancelReason { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }

        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public string DepositAccountName { get; set; }
        public string JournalReference { get; set; }

        public List<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
    }

    public class PaymentAllocation
    {
        public int AllocationID { get; set; }
        public int? PaymentID { get; set; }
        public int? SalesReturnID { get; set; }
        public int InvoiceID { get; set; }
        public decimal Amount { get; set; }
        public DateTime AllocationDate { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }

        public string InvoiceNumber { get; set; }
        public string SourceNumber { get; set; }     // payment or credit note number
        public string SourceType { get; set; }       // Payment | CreditNote
    }

    #endregion

    #region Return / credit note

    public class SalesReturn
    {
        public int SalesReturnID { get; set; }
        public string ReturnNumber { get; set; }
        public DateTime ReturnDate { get; set; }
        public int CustomerID { get; set; }
        public int? InvoiceID { get; set; }
        public string ReturnType { get; set; } = "GoodsReturn";   // GoodsReturn | PriceAdjustment
        public string Reason { get; set; }
        public int OrganizationID { get; set; }
        public int ProjectID { get; set; }
        public string Status { get; set; } = "Draft";
        public decimal SubTotal { get; set; }
        public decimal LineDiscountAmount { get; set; }   // not stored: sum of line discounts (display)
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AllocatedAmount { get; set; }
        public long? TransactionID { get; set; }
        public string Notes { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? PostedDate { get; set; }
        public Guid? PostedBy { get; set; }
        public DateTime? CancelledDate { get; set; }
        public Guid? CancelledBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public string InvoiceNumber { get; set; }
        public string JournalReference { get; set; }
        public decimal UnallocatedAmount { get { return TotalAmount - AllocatedAmount; } }

        public List<SalesReturnLine> Lines { get; set; } = new List<SalesReturnLine>();
    }

    public class SalesReturnLine : SalesDocumentLine
    {
        public int SalesReturnDetailID { get; set; }
        public int SalesReturnID { get; set; }
        public int? InvoiceDetailID { get; set; }
    }

    #endregion

    #region Commission

    public class SalesCommission
    {
        public int CommissionID { get; set; }
        public int SalespersonID { get; set; }
        public int InvoiceID { get; set; }
        public decimal BaseAmount { get; set; }
        public decimal CommissionPercent { get; set; }
        public decimal CommissionAmount { get; set; }
        public string Status { get; set; }
        public int? PayrollPeriodID { get; set; }
        public int? BonusEntryID { get; set; }
        public Guid? ApprovedBy { get; set; }
        public DateTime? ApprovedOn { get; set; }
        public DateTime CreatedDate { get; set; }

        public string SalespersonName { get; set; }
        public int EmployeeID { get; set; }
        public string InvoiceNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string CustomerName { get; set; }
        public string PeriodName { get; set; }
    }

    #endregion

    #region Reports

    public class CustomerLedgerEntry
    {
        public int CustomerID { get; set; }
        public DateTime EntryDate { get; set; }
        public string EntryType { get; set; }
        public int? DocumentID { get; set; }
        public string DocumentNumber { get; set; }
        public string Description { get; set; }
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }

    public class CustomerStatement
    {
        public Customer Customer { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal ClosingBalance { get; set; }
        public List<CustomerLedgerEntry> Entries { get; set; } = new List<CustomerLedgerEntry>();
    }

    public class InvoiceOutstanding
    {
        public int InvoiceID { get; set; }
        public string InvoiceNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public DateTime DueDate { get; set; }
        public int CustomerID { get; set; }
        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal CreditedAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public int DaysOverdue { get; set; }
        public string AgingBucket { get; set; }
    }

    public class CustomerAgingRow
    {
        public int CustomerID { get; set; }
        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public decimal Current { get; set; }
        public decimal Days1To30 { get; set; }
        public decimal Days31To60 { get; set; }
        public decimal Days61To90 { get; set; }
        public decimal Over90 { get; set; }
        public decimal TotalDue { get; set; }
        public decimal UnappliedCredits { get; set; }
    }

    public class SalesSummaryRow
    {
        public string GroupKey { get; set; }
        public string GroupName { get; set; }
        public int DocumentCount { get; set; }
        public decimal Quantity { get; set; }
        public decimal NetSales { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal Returns { get; set; }
    }

    public class SalesDashboard
    {
        public decimal SalesThisMonth { get; set; }
        public decimal SalesLastMonth { get; set; }
        public decimal ReceiptsThisMonth { get; set; }
        public decimal TotalReceivable { get; set; }
        public decimal OverdueReceivable { get; set; }
        public int OpenQuotations { get; set; }
        public int OpenOrders { get; set; }
        public int DraftInvoices { get; set; }
        public int OverdueInvoices { get; set; }
        public List<SalesSummaryRow> TopCustomers { get; set; } = new List<SalesSummaryRow>();
        public List<SalesSummaryRow> MonthlySales { get; set; } = new List<SalesSummaryRow>();
    }

    public class SalesDocumentFilter
    {
        public int? CustomerID { get; set; }
        public string Status { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string Search { get; set; }
        public int? SalesOrderID { get; set; }
    }

    #endregion
}
