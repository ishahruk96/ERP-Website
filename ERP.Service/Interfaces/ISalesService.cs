using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface ISalesService
    {
        #region Masters
        Task<IEnumerable<CustomerGroup>> GetCustomerGroupsAsync(bool activeOnly = false);
        Task<CustomerGroup> GetCustomerGroupByIdAsync(int id);
        Task<int> SaveCustomerGroupAsync(CustomerGroup group, Guid userId);
        Task<(bool Success, string Message)> DeleteCustomerGroupAsync(int id);

        Task<IEnumerable<Customer>> GetCustomersAsync(string search = null, int? groupId = null, bool activeOnly = false);
        Task<Customer> GetCustomerByIdAsync(int id);
        Task<int> SaveCustomerAsync(Customer customer, Guid userId);
        Task<(bool Success, string Message)> DeleteCustomerAsync(int id, Guid userId);

        Task<IEnumerable<Product>> GetProductsAsync(string search = null, bool activeOnly = false);
        Task<Product> GetProductByIdAsync(int id);
        Task<int> SaveProductAsync(Product product, Guid userId);
        Task<(bool Success, string Message)> DeleteProductAsync(int id, Guid userId);

        Task<IEnumerable<SalesPrice>> GetSalesPricesAsync(int? productId = null);
        Task<int> SaveSalesPriceAsync(SalesPrice price, Guid userId);
        Task<bool> DeleteSalesPriceAsync(int id);
        Task<PriceQuote> GetPriceAsync(int productId, int? customerId, decimal quantity, DateTime? date = null);

        Task<IEnumerable<Salesperson>> GetSalespersonsAsync(bool activeOnly = false);
        Task<int> SaveSalespersonAsync(Salesperson salesperson, Guid userId);
        #endregion

        #region Quotations
        Task<IEnumerable<SalesQuotation>> GetQuotationsAsync(SalesDocumentFilter filter);
        Task<SalesQuotation> GetQuotationByIdAsync(int id);
        Task<int> SaveQuotationAsync(SalesQuotation quotation, Guid userId);
        Task<bool> ChangeQuotationStatusAsync(int id, string action, Guid userId);
        Task<int> ConvertQuotationToOrderAsync(int quotationId, Guid userId);
        #endregion

        #region Orders
        Task<IEnumerable<SalesOrder>> GetOrdersAsync(SalesDocumentFilter filter);
        Task<SalesOrder> GetOrderByIdAsync(int id);
        Task<int> SaveOrderAsync(SalesOrder order, Guid userId);
        Task<bool> ChangeOrderStatusAsync(int id, string action, Guid userId);
        #endregion

        #region Deliveries
        Task<IEnumerable<Delivery>> GetDeliveriesAsync(SalesDocumentFilter filter, int? salesOrderId = null);
        Task<Delivery> GetDeliveryByIdAsync(int id);
        Task<int> CreateDeliveryAsync(Delivery delivery, Guid userId);
        Task<bool> CancelDeliveryAsync(int id, Guid userId);
        #endregion

        #region Invoices
        Task<IEnumerable<SalesInvoice>> GetInvoicesAsync(SalesDocumentFilter filter);
        Task<SalesInvoice> GetInvoiceByIdAsync(int id);
        Task<SalesInvoice> BuildInvoiceFromOrderAsync(int salesOrderId);
        Task<int> SaveInvoiceAsync(SalesInvoice invoice, Guid userId);
        Task<bool> DeleteDraftInvoiceAsync(int id);
        Task<long> PostInvoiceAsync(int invoiceId, Guid userId);
        Task<bool> CancelInvoiceAsync(int invoiceId, string reason, Guid userId);
        Task<IEnumerable<InvoiceOutstanding>> GetOutstandingInvoicesAsync(int? customerId);
        #endregion

        #region Payments
        Task<IEnumerable<CustomerPayment>> GetPaymentsAsync(SalesDocumentFilter filter);
        Task<CustomerPayment> GetPaymentByIdAsync(int id);
        Task<int> ReceivePaymentAsync(CustomerPayment payment, Guid userId);
        Task<bool> AllocatePaymentAsync(int paymentId, List<PaymentAllocation> allocations, Guid userId);
        Task<bool> CancelPaymentAsync(int paymentId, string reason, Guid userId);
        #endregion

        #region Returns / credit notes
        Task<IEnumerable<SalesReturn>> GetReturnsAsync(SalesDocumentFilter filter);
        Task<SalesReturn> GetReturnByIdAsync(int id);
        Task<SalesReturn> BuildReturnFromInvoiceAsync(int invoiceId);
        Task<int> SaveReturnAsync(SalesReturn salesReturn, Guid userId);
        Task<bool> DeleteDraftReturnAsync(int id);
        Task<long> PostReturnAsync(int returnId, Guid userId);
        Task<bool> CancelReturnAsync(int returnId, string reason, Guid userId);
        Task<bool> AllocateCreditNoteAsync(int returnId, List<PaymentAllocation> allocations, Guid userId);
        #endregion

        #region Commissions
        Task<IEnumerable<SalesCommission>> GetCommissionsAsync(int? salespersonId, string status, DateTime? fromDate, DateTime? toDate);
        Task<int> ApproveCommissionsAsync(List<int> commissionIds, Guid userId);
        Task<int> TransferCommissionsToPayrollAsync(List<int> commissionIds, int payrollPeriodId, Guid userId);
        #endregion

        #region Reports
        Task<CustomerStatement> GetCustomerStatementAsync(int customerId, DateTime fromDate, DateTime toDate);
        Task<IEnumerable<CustomerAgingRow>> GetCustomerAgingAsync();
        Task<IEnumerable<SalesSummaryRow>> GetSalesSummaryAsync(DateTime fromDate, DateTime toDate, string groupBy);
        Task<SalesDashboard> GetDashboardAsync();
        #endregion
    }
}
