using ERP.Common.Models;
using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface ISalesRepository
    {
        #region Masters
        Task<IEnumerable<CustomerGroup>> GetCustomerGroupsAsync(bool activeOnly);
        Task<CustomerGroup> GetCustomerGroupByIdAsync(int id);
        Task<int> SaveCustomerGroupAsync(CustomerGroup group);
        Task<(bool Success, string Message)> DeleteCustomerGroupAsync(int id);

        Task<IEnumerable<Customer>> GetCustomersAsync(string search, int? groupId, bool activeOnly);
        Task<Customer> GetCustomerByIdAsync(int id);
        Task<int> SaveCustomerAsync(Customer customer);
        Task<(bool Success, string Message)> DeleteCustomerAsync(int id, Guid? userId);
        Task<bool> CustomerCodeExistsAsync(string code, int excludeId);
        Task<decimal> GetCustomerBalanceAsync(int customerId);

        Task<IEnumerable<Product>> GetProductsAsync(string search, bool activeOnly);
        Task<Product> GetProductByIdAsync(int id);
        Task<IEnumerable<Product>> GetProductsByIdsAsync(IEnumerable<int> ids);
        Task<int> SaveProductAsync(Product product);
        Task<(bool Success, string Message)> DeleteProductAsync(int id, Guid? userId);
        Task<bool> ProductCodeExistsAsync(string code, int excludeId);

        Task<IEnumerable<SalesPrice>> GetSalesPricesAsync(int? productId);
        Task<int> SaveSalesPriceAsync(SalesPrice price);
        Task<bool> DeleteSalesPriceAsync(int id);
        Task<IEnumerable<SalesPrice>> GetApplicablePriceRulesAsync(int productId, int? customerId, int? customerGroupId, decimal quantity, DateTime date);

        Task<IEnumerable<Salesperson>> GetSalespersonsAsync(bool activeOnly);
        Task<Salesperson> GetSalespersonByIdAsync(int id);
        Task<int> SaveSalespersonAsync(Salesperson salesperson);
        #endregion

        #region Quotations
        Task<IEnumerable<SalesQuotation>> GetQuotationsAsync(SalesDocumentFilter filter);
        Task<SalesQuotation> GetQuotationByIdAsync(int id);
        Task<int> SaveQuotationAsync(SalesQuotation quotation);
        Task<bool> SetQuotationStatusAsync(int id, string newStatus, string[] fromStatuses, Guid? userId);
        Task<int> ConvertQuotationToOrderAsync(int quotationId, SalesOrder order);
        #endregion

        #region Orders
        Task<IEnumerable<SalesOrder>> GetOrdersAsync(SalesDocumentFilter filter);
        Task<SalesOrder> GetOrderByIdAsync(int id);
        Task<int> SaveOrderAsync(SalesOrder order);
        Task<bool> SetOrderStatusAsync(int id, string newStatus, string[] fromStatuses, Guid? userId);
        #endregion

        #region Deliveries
        Task<IEnumerable<Delivery>> GetDeliveriesAsync(SalesDocumentFilter filter, int? salesOrderId);
        Task<Delivery> GetDeliveryByIdAsync(int id);
        Task<int> CreateDeliveryAsync(Delivery delivery);
        Task<bool> CancelDeliveryAsync(int id, Guid? userId);
        #endregion

        #region Invoices
        Task<IEnumerable<SalesInvoice>> GetInvoicesAsync(SalesDocumentFilter filter);
        Task<SalesInvoice> GetInvoiceByIdAsync(int id);
        Task<int> SaveInvoiceAsync(SalesInvoice invoice);
        Task<bool> DeleteDraftInvoiceAsync(int id);
        Task<long> PostInvoiceAsync(int invoiceId, JournalPostingRequest journal, Guid? userId);
        Task<bool> CancelInvoiceAsync(int invoiceId, string reason, Guid? userId);
        Task<IEnumerable<InvoiceOutstanding>> GetOutstandingInvoicesAsync(int? customerId);
        #endregion

        #region Payments
        Task<IEnumerable<CustomerPayment>> GetPaymentsAsync(SalesDocumentFilter filter);
        Task<CustomerPayment> GetPaymentByIdAsync(int id);
        Task<int> CreatePaymentAsync(CustomerPayment payment, JournalPostingRequest journal);
        Task<bool> AllocatePaymentAsync(int paymentId, List<PaymentAllocation> allocations, Guid? userId);
        Task<bool> CancelPaymentAsync(int paymentId, string reason, Guid? userId);
        #endregion

        #region Returns / credit notes
        Task<IEnumerable<SalesReturn>> GetReturnsAsync(SalesDocumentFilter filter);
        Task<SalesReturn> GetReturnByIdAsync(int id);
        Task<int> SaveReturnAsync(SalesReturn salesReturn);
        Task<bool> DeleteDraftReturnAsync(int id);
        Task<long> PostReturnAsync(int returnId, JournalPostingRequest journal, Guid? userId);
        Task<bool> CancelReturnAsync(int returnId, string reason, Guid? userId);
        Task<bool> AllocateCreditNoteAsync(int returnId, List<PaymentAllocation> allocations, Guid? userId);
        Task<IEnumerable<SalesInvoiceLine>> GetReturnableInvoiceLinesAsync(int invoiceId, int? excludeReturnId);
        #endregion

        #region Commissions
        Task<IEnumerable<SalesCommission>> GetCommissionsAsync(int? salespersonId, string status, DateTime? fromDate, DateTime? toDate);
        Task<int> ApproveCommissionsAsync(IEnumerable<int> commissionIds, Guid? userId);
        Task<int> TransferCommissionsToPayrollAsync(IEnumerable<int> commissionIds, int payrollPeriodId, Guid? userId);
        #endregion

        #region Reports
        Task<CustomerStatement> GetCustomerStatementAsync(int customerId, DateTime fromDate, DateTime toDate);
        Task<IEnumerable<CustomerAgingRow>> GetCustomerAgingAsync();
        Task<IEnumerable<SalesSummaryRow>> GetSalesSummaryAsync(DateTime fromDate, DateTime toDate, string groupBy);
        Task<SalesDashboard> GetDashboardAsync();
        #endregion
    }
}
