// ERP.Web/Controllers/Api/SalesApiController.cs
using ERP.Common.Models.Sales;
using ERP.Common.Security;
using ERP.Web.Filters;
using ERP.Service.Interfaces;
using ERP.Web.Handlers;
using log4net;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Http;

// Use aliases to resolve ambiguity
using Http = System.Web.Http;
using Mvc = System.Web.Mvc;

namespace ERP.Web.Controllers.Api
{
    /// <summary>
    /// REST API for the Sales module (JWT protected, same conventions as the other api/* controllers).
    /// Business rule violations (validation, workflow, credit limit, posting setup) return 400 with the message;
    /// unexpected failures return 500.
    /// </summary>
    [Http.RoutePrefix("api/sales")]
    /// <remarks>Phase 3 (D1): the same role rules as the Sales MVC pages (SalesView / SalesEntry / SalesManage / SalesFinance).</remarks>
    [JwtAuthenticationWrite(ErpRoles.SalesView, ErpRoles.SalesEntry)]
    public class SalesApiController : BaseApiController
    {
        private readonly ISalesService _sales;

        public SalesApiController()
        {
            _sales = (ISalesService)Mvc.DependencyResolver.Current.GetService(typeof(ISalesService));
        }

        public SalesApiController(ISalesService sales, ILog logger)
            : base()
        {
            _sales = sales;
            _logger = logger;
        }

        #region Helpers

        private async Task<IHttpActionResult> Run<T>(Func<Task<T>> action, string successMessage, string errorMessage)
        {
            try
            {
                var result = await action();
                return SuccessResponse(result, successMessage);
            }
            catch (InvalidOperationException ex) { return BadRequestResponse(ex.Message); }
            catch (ArgumentException ex) { return BadRequestResponse(ex.Message); }
            catch (UnauthorizedAccessException ex) { return UnauthorizedResponse(ex.Message); }
            catch (Exception ex) { return ErrorResponse(ex, errorMessage); }
        }

        private Task<IHttpActionResult> Denied(string op, string type)
            => Task.FromResult(ForbiddenResponse($"Access denied: the {GetCurrentRoleName()} role is not allowed to {op} this {type}."));

        private async Task<IHttpActionResult> Find<T>(Func<Task<T>> action, string what) where T : class
        {
            try
            {
                var result = await action();
                return result == null ? NotFoundResponse($"{what} not found") : SuccessResponse(result, $"{what} retrieved successfully");
            }
            catch (InvalidOperationException ex) { return BadRequestResponse(ex.Message); }
            catch (Exception ex) { return ErrorResponse(ex, $"Failed to retrieve {what.ToLowerInvariant()}"); }
        }

        private async Task<IHttpActionResult> Result((bool Success, string Message) r)
        {
            await Task.CompletedTask;
            return r.Success ? SuccessResponse(true, r.Message) : BadRequestResponse(r.Message);
        }

        private static SalesDocumentFilter Filter(int? customerId, string status, DateTime? fromDate, DateTime? toDate, string search, int? salesOrderId = null)
        {
            return new SalesDocumentFilter { CustomerID = customerId, Status = status, FromDate = fromDate, ToDate = toDate, Search = search, SalesOrderID = salesOrderId };
        }

        #endregion

        #region Dashboard & reports

        [Http.HttpGet, Http.Route("dashboard")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetDashboard()
            => Run(() => _sales.GetDashboardAsync(), "Sales dashboard retrieved", "Failed to load sales dashboard");

        [Http.HttpGet, Http.Route("reports/aging")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetAging()
            => Run(() => _sales.GetCustomerAgingAsync(), "Aging retrieved", "Failed to load aging");

        /// <param name="groupBy">customer | product | salesperson | month</param>
        [Http.HttpGet, Http.Route("reports/summary")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetSalesSummary(DateTime fromDate, DateTime toDate, string groupBy = "customer")
            => Run(() => _sales.GetSalesSummaryAsync(fromDate, toDate, groupBy), "Sales summary retrieved", "Failed to load sales summary");

        #endregion

        #region Customer groups

        [Http.HttpGet, Http.Route("customer-groups")]
        public Task<IHttpActionResult> GetCustomerGroups(bool activeOnly = false)
            => Run(() => _sales.GetCustomerGroupsAsync(activeOnly), "Customer groups retrieved", "Failed to retrieve customer groups");

        [Http.HttpGet, Http.Route("customer-groups/{id:int}")]
        public Task<IHttpActionResult> GetCustomerGroup(int id) => Find(() => _sales.GetCustomerGroupByIdAsync(id), "Customer group");

        [Http.HttpPost, Http.Route("customer-groups")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CreateCustomerGroup([FromBody] CustomerGroup model)
        {
            if (model != null) model.CustomerGroupID = 0;
            return Run(() => _sales.SaveCustomerGroupAsync(model, GetCurrentUserId()), "Customer group created", "Failed to create customer group");
        }

        [Http.HttpPut, Http.Route("customer-groups/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> UpdateCustomerGroup(int id, [FromBody] CustomerGroup model)
        {
            if (model != null) model.CustomerGroupID = id;
            return Run(() => _sales.SaveCustomerGroupAsync(model, GetCurrentUserId()), "Customer group updated", "Failed to update customer group");
        }

        [Http.HttpDelete, Http.Route("customer-groups/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public async Task<IHttpActionResult> DeleteCustomerGroup(int id)
        {
            try { return await Result(await _sales.DeleteCustomerGroupAsync(id)); }
            catch (Exception ex) { return ErrorResponse(ex, "Failed to delete customer group"); }
        }

        #endregion

        #region Customers

        [Http.HttpGet, Http.Route("customers")]
        public Task<IHttpActionResult> GetCustomers(string search = null, int? groupId = null, bool activeOnly = false)
            => Run(() => _sales.GetCustomersAsync(search, groupId, activeOnly), "Customers retrieved", "Failed to retrieve customers");

        [Http.HttpGet, Http.Route("customers/{id:int}")]
        public Task<IHttpActionResult> GetCustomer(int id) => Find(() => _sales.GetCustomerByIdAsync(id), "Customer");

        [Http.HttpPost, Http.Route("customers")]
        public Task<IHttpActionResult> CreateCustomer([FromBody] Customer model)
        {
            if (model != null) model.CustomerID = 0;
            return Run(() => _sales.SaveCustomerAsync(model, GetCurrentUserId()), "Customer created", "Failed to create customer");
        }

        [Http.HttpPut, Http.Route("customers/{id:int}")]
        public Task<IHttpActionResult> UpdateCustomer(int id, [FromBody] Customer model)
        {
            if (model != null) model.CustomerID = id;
            return Run(() => _sales.SaveCustomerAsync(model, GetCurrentUserId()), "Customer updated", "Failed to update customer");
        }

        [Http.HttpDelete, Http.Route("customers/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public async Task<IHttpActionResult> DeleteCustomer(int id)
        {
            try { return await Result(await _sales.DeleteCustomerAsync(id, GetCurrentUserId())); }
            catch (Exception ex) { return ErrorResponse(ex, "Failed to delete customer"); }
        }

        [Http.HttpGet, Http.Route("customers/{id:int}/statement")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetStatement(int id, DateTime fromDate, DateTime toDate)
            => Run(() => _sales.GetCustomerStatementAsync(id, fromDate, toDate), "Statement retrieved", "Failed to load statement");

        [Http.HttpGet, Http.Route("customers/{id:int}/outstanding-invoices")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetCustomerOutstanding(int id)
            => Run(() => _sales.GetOutstandingInvoicesAsync(id), "Outstanding invoices retrieved", "Failed to load outstanding invoices");

        #endregion

        #region Products & pricing

        [Http.HttpGet, Http.Route("products")]
        public Task<IHttpActionResult> GetProducts(string search = null, bool activeOnly = false)
            => Run(() => _sales.GetProductsAsync(search, activeOnly), "Products retrieved", "Failed to retrieve products");

        [Http.HttpGet, Http.Route("products/{id:int}")]
        public Task<IHttpActionResult> GetProduct(int id) => Find(() => _sales.GetProductByIdAsync(id), "Product");

        [Http.HttpPost, Http.Route("products")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CreateProduct([FromBody] Product model)
        {
            if (model != null) model.ProductID = 0;
            return Run(() => _sales.SaveProductAsync(model, GetCurrentUserId()), "Product created", "Failed to create product");
        }

        [Http.HttpPut, Http.Route("products/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> UpdateProduct(int id, [FromBody] Product model)
        {
            if (model != null) model.ProductID = id;
            return Run(() => _sales.SaveProductAsync(model, GetCurrentUserId()), "Product updated", "Failed to update product");
        }

        [Http.HttpDelete, Http.Route("products/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public async Task<IHttpActionResult> DeleteProduct(int id)
        {
            try { return await Result(await _sales.DeleteProductAsync(id, GetCurrentUserId())); }
            catch (Exception ex) { return ErrorResponse(ex, "Failed to delete product"); }
        }

        /// <summary>Resolved selling price (price rules + group discount) for a customer and quantity.</summary>
        [Http.HttpGet, Http.Route("products/{id:int}/price")]
        public Task<IHttpActionResult> GetPrice(int id, int? customerId = null, decimal quantity = 1, DateTime? date = null)
            => Run(() => _sales.GetPriceAsync(id, customerId, quantity, date), "Price resolved", "Failed to resolve price");

        [Http.HttpGet, Http.Route("price-rules")]
        public Task<IHttpActionResult> GetPriceRules(int? productId = null)
            => Run(() => _sales.GetSalesPricesAsync(productId), "Price rules retrieved", "Failed to retrieve price rules");

        [Http.HttpPost, Http.Route("price-rules")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CreatePriceRule([FromBody] SalesPrice model)
        {
            if (model != null) model.SalesPriceID = 0;
            return Run(() => _sales.SaveSalesPriceAsync(model, GetCurrentUserId()), "Price rule created", "Failed to create price rule");
        }

        [Http.HttpPut, Http.Route("price-rules/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> UpdatePriceRule(int id, [FromBody] SalesPrice model)
        {
            if (model != null) model.SalesPriceID = id;
            return Run(() => _sales.SaveSalesPriceAsync(model, GetCurrentUserId()), "Price rule updated", "Failed to update price rule");
        }

        [Http.HttpDelete, Http.Route("price-rules/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> DeletePriceRule(int id)
            => Run(() => _sales.DeleteSalesPriceAsync(id), "Price rule deleted", "Failed to delete price rule");

        #endregion

        #region Salespersons

        [Http.HttpGet, Http.Route("salespersons")]
        public Task<IHttpActionResult> GetSalespersons(bool activeOnly = false)
            => Run(() => _sales.GetSalespersonsAsync(activeOnly), "Salespersons retrieved", "Failed to retrieve salespersons");

        [Http.HttpPost, Http.Route("salespersons")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CreateSalesperson([FromBody] Salesperson model)
        {
            if (model != null) model.SalespersonID = 0;
            return Run(() => _sales.SaveSalespersonAsync(model, GetCurrentUserId()), "Salesperson created", "Failed to create salesperson");
        }

        [Http.HttpPut, Http.Route("salespersons/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> UpdateSalesperson(int id, [FromBody] Salesperson model)
        {
            if (model != null) model.SalespersonID = id;
            return Run(() => _sales.SaveSalespersonAsync(model, GetCurrentUserId()), "Salesperson updated", "Failed to update salesperson");
        }

        #endregion

        #region Quotations

        [Http.HttpGet, Http.Route("quotations")]
        public Task<IHttpActionResult> GetQuotations(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
            => Run(() => _sales.GetQuotationsAsync(Filter(customerId, status, fromDate, toDate, search)), "Quotations retrieved", "Failed to retrieve quotations");

        [Http.HttpGet, Http.Route("quotations/{id:int}")]
        public Task<IHttpActionResult> GetQuotation(int id) => Find(() => _sales.GetQuotationByIdAsync(id), "Quotation");

        [Http.HttpPost, Http.Route("quotations")]
        public Task<IHttpActionResult> CreateQuotation([FromBody] SalesQuotation model)
        {
            if (model != null) model.QuotationID = 0;
            return Run(() => _sales.SaveQuotationAsync(model, GetCurrentUserId()), "Quotation created", "Failed to create quotation");
        }

        [Http.HttpPut, Http.Route("quotations/{id:int}")]
        public Task<IHttpActionResult> UpdateQuotation(int id, [FromBody] SalesQuotation model)
        {
            if (model != null) model.QuotationID = id;
            return Run(() => _sales.SaveQuotationAsync(model, GetCurrentUserId()), "Quotation updated", "Failed to update quotation");
        }

        /// <param name="op">send | accept | reject | cancel | reopen</param>
        [Http.HttpPost, Http.Route("quotations/{id:int}/{op:regex(^(send|accept|reject|cancel|reopen)$)}")]
        public Task<IHttpActionResult> QuotationAction(int id, string op)
            => !SalesActionRules.IsAllowed(GetCurrentRoleName(), "quotation", op) ? Denied(op, "quotation") : Run(() => _sales.ChangeQuotationStatusAsync(id, op, GetCurrentUserId()), $"Quotation {op} done", "Failed to update quotation");

        /// <summary>Creates a draft sales order from the quotation; returns the new SalesOrderID.</summary>
        [Http.HttpPost, Http.Route("quotations/{id:int}/convert")]
        public Task<IHttpActionResult> ConvertQuotation(int id)
            => Run(() => _sales.ConvertQuotationToOrderAsync(id, GetCurrentUserId()), "Sales order created from quotation", "Failed to convert quotation");

        #endregion

        #region Orders & deliveries

        [Http.HttpGet, Http.Route("orders")]
        public Task<IHttpActionResult> GetOrders(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
            => Run(() => _sales.GetOrdersAsync(Filter(customerId, status, fromDate, toDate, search)), "Sales orders retrieved", "Failed to retrieve sales orders");

        [Http.HttpGet, Http.Route("orders/{id:int}")]
        public Task<IHttpActionResult> GetOrder(int id) => Find(() => _sales.GetOrderByIdAsync(id), "Sales order");

        [Http.HttpPost, Http.Route("orders")]
        public Task<IHttpActionResult> CreateOrder([FromBody] SalesOrder model)
        {
            if (model != null) model.SalesOrderID = 0;
            return Run(() => _sales.SaveOrderAsync(model, GetCurrentUserId()), "Sales order created", "Failed to create sales order");
        }

        [Http.HttpPut, Http.Route("orders/{id:int}")]
        public Task<IHttpActionResult> UpdateOrder(int id, [FromBody] SalesOrder model)
        {
            if (model != null) model.SalesOrderID = id;
            return Run(() => _sales.SaveOrderAsync(model, GetCurrentUserId()), "Sales order updated", "Failed to update sales order");
        }

        /// <param name="op">confirm | cancel | close | reopen | draft</param>
        [Http.HttpPost, Http.Route("orders/{id:int}/{op:regex(^(confirm|cancel|close|reopen|draft)$)}")]
        public Task<IHttpActionResult> OrderAction(int id, string op)
            => !SalesActionRules.IsAllowed(GetCurrentRoleName(), "order", op) ? Denied(op, "order") : Run(() => _sales.ChangeOrderStatusAsync(id, op, GetCurrentUserId()), $"Sales order {op} done", "Failed to update sales order");

        /// <summary>Draft invoice (not saved) with the quantities still to be invoiced.</summary>
        [Http.HttpGet, Http.Route("orders/{id:int}/invoice-draft")]
        public Task<IHttpActionResult> GetInvoiceDraft(int id)
            => Run(() => _sales.BuildInvoiceFromOrderAsync(id), "Invoice draft prepared", "Failed to prepare invoice");

        [Http.HttpGet, Http.Route("orders/{id:int}/deliveries")]
        public Task<IHttpActionResult> GetOrderDeliveries(int id)
            => Run(() => _sales.GetDeliveriesAsync(null, id), "Deliveries retrieved", "Failed to retrieve deliveries");

        [Http.HttpGet, Http.Route("orders/{id:int}/invoices")]
        public Task<IHttpActionResult> GetOrderInvoices(int id)
            => Run(() => _sales.GetInvoicesAsync(Filter(null, null, null, null, null, id)), "Invoices retrieved", "Failed to retrieve invoices");

        [Http.HttpPost, Http.Route("orders/{id:int}/deliveries")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CreateDelivery(int id, [FromBody] Delivery model)
        {
            if (model != null) model.SalesOrderID = id;
            return Run(() => _sales.CreateDeliveryAsync(model, GetCurrentUserId()), "Delivery created", "Failed to create delivery");
        }

        [Http.HttpGet, Http.Route("deliveries")]
        public Task<IHttpActionResult> GetDeliveries(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
            => Run(() => _sales.GetDeliveriesAsync(Filter(customerId, status, fromDate, toDate, search)), "Deliveries retrieved", "Failed to retrieve deliveries");

        [Http.HttpGet, Http.Route("deliveries/{id:int}")]
        public Task<IHttpActionResult> GetDelivery(int id) => Find(() => _sales.GetDeliveryByIdAsync(id), "Delivery");

        [Http.HttpPost, Http.Route("deliveries/{id:int}/cancel")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CancelDelivery(int id)
            => Run(() => _sales.CancelDeliveryAsync(id, GetCurrentUserId()), "Delivery cancelled", "Failed to cancel delivery");

        #endregion

        #region Invoices

        [Http.HttpGet, Http.Route("invoices")]
        public Task<IHttpActionResult> GetInvoices(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null, int? salesOrderId = null)
            => Run(() => _sales.GetInvoicesAsync(Filter(customerId, status, fromDate, toDate, search, salesOrderId)), "Invoices retrieved", "Failed to retrieve invoices");

        [Http.HttpGet, Http.Route("invoices/outstanding")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetOutstandingInvoices(int? customerId = null)
            => Run(() => _sales.GetOutstandingInvoicesAsync(customerId), "Outstanding invoices retrieved", "Failed to retrieve outstanding invoices");

        [Http.HttpGet, Http.Route("invoices/{id:int}")]
        public Task<IHttpActionResult> GetInvoice(int id) => Find(() => _sales.GetInvoiceByIdAsync(id), "Invoice");

        [Http.HttpPost, Http.Route("invoices")]
        public Task<IHttpActionResult> CreateInvoice([FromBody] SalesInvoice model)
        {
            if (model != null) model.InvoiceID = 0;
            return Run(() => _sales.SaveInvoiceAsync(model, GetCurrentUserId()), "Draft invoice created", "Failed to create invoice");
        }

        [Http.HttpPut, Http.Route("invoices/{id:int}")]
        public Task<IHttpActionResult> UpdateInvoice(int id, [FromBody] SalesInvoice model)
        {
            if (model != null) model.InvoiceID = id;
            return Run(() => _sales.SaveInvoiceAsync(model, GetCurrentUserId()), "Draft invoice updated", "Failed to update invoice");
        }

        [Http.HttpDelete, Http.Route("invoices/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> DeleteInvoice(int id)
            => Run(() => _sales.DeleteDraftInvoiceAsync(id), "Draft invoice deleted", "Failed to delete invoice");

        /// <summary>Posts the invoice to the ledger; returns the journal TransactionID.</summary>
        [Http.HttpPost, Http.Route("invoices/{id:int}/post")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> PostInvoice(int id)
            => Run(() => _sales.PostInvoiceAsync(id, GetCurrentUserId()), "Invoice posted", "Failed to post invoice");

        [Http.HttpPost, Http.Route("invoices/{id:int}/cancel")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CancelInvoice(int id, [FromBody] SalesReasonRequest request)
            => Run(() => _sales.CancelInvoiceAsync(id, request?.Reason, GetCurrentUserId()), "Invoice cancelled and reversed", "Failed to cancel invoice");

        /// <summary>Draft credit note (not saved) with the returnable lines of the invoice.</summary>
        [Http.HttpGet, Http.Route("invoices/{id:int}/return-draft")]
        public Task<IHttpActionResult> GetReturnDraft(int id)
            => Run(() => _sales.BuildReturnFromInvoiceAsync(id), "Return draft prepared", "Failed to prepare return");

        #endregion

        #region Payments

        [Http.HttpGet, Http.Route("payments")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetPayments(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
            => Run(() => _sales.GetPaymentsAsync(Filter(customerId, status, fromDate, toDate, search)), "Payments retrieved", "Failed to retrieve payments");

        [Http.HttpGet, Http.Route("payments/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetPayment(int id) => Find(() => _sales.GetPaymentByIdAsync(id), "Payment");

        /// <summary>Receives and posts a payment (optionally with invoice allocations); returns the PaymentID.</summary>
        [Http.HttpPost, Http.Route("payments")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> ReceivePayment([FromBody] CustomerPayment model)
        {
            if (model != null) model.PaymentID = 0;
            return Run(() => _sales.ReceivePaymentAsync(model, GetCurrentUserId()), "Payment received and posted", "Failed to receive payment");
        }

        [Http.HttpPost, Http.Route("payments/{id:int}/allocations")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> AllocatePayment(int id, [FromBody] SalesAllocationRequest request)
            => Run(() => _sales.AllocatePaymentAsync(id, request?.Allocations, GetCurrentUserId()), "Payment allocated", "Failed to allocate payment");

        [Http.HttpPost, Http.Route("payments/{id:int}/cancel")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CancelPayment(int id, [FromBody] SalesReasonRequest request)
            => Run(() => _sales.CancelPaymentAsync(id, request?.Reason, GetCurrentUserId()), "Payment cancelled and reversed", "Failed to cancel payment");

        #endregion

        #region Returns / credit notes

        [Http.HttpGet, Http.Route("returns")]
        public Task<IHttpActionResult> GetReturns(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
            => Run(() => _sales.GetReturnsAsync(Filter(customerId, status, fromDate, toDate, search)), "Credit notes retrieved", "Failed to retrieve credit notes");

        [Http.HttpGet, Http.Route("returns/{id:int}")]
        public Task<IHttpActionResult> GetReturn(int id) => Find(() => _sales.GetReturnByIdAsync(id), "Credit note");

        [Http.HttpPost, Http.Route("returns")]
        public Task<IHttpActionResult> CreateReturn([FromBody] SalesReturn model)
        {
            if (model != null) model.SalesReturnID = 0;
            return Run(() => _sales.SaveReturnAsync(model, GetCurrentUserId()), "Draft credit note created", "Failed to create credit note");
        }

        [Http.HttpPut, Http.Route("returns/{id:int}")]
        public Task<IHttpActionResult> UpdateReturn(int id, [FromBody] SalesReturn model)
        {
            if (model != null) model.SalesReturnID = id;
            return Run(() => _sales.SaveReturnAsync(model, GetCurrentUserId()), "Draft credit note updated", "Failed to update credit note");
        }

        [Http.HttpDelete, Http.Route("returns/{id:int}")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> DeleteReturn(int id)
            => Run(() => _sales.DeleteDraftReturnAsync(id), "Draft credit note deleted", "Failed to delete credit note");

        [Http.HttpPost, Http.Route("returns/{id:int}/post")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> PostReturn(int id)
            => Run(() => _sales.PostReturnAsync(id, GetCurrentUserId()), "Credit note posted", "Failed to post credit note");

        [Http.HttpPost, Http.Route("returns/{id:int}/cancel")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> CancelReturn(int id, [FromBody] SalesReasonRequest request)
            => Run(() => _sales.CancelReturnAsync(id, request?.Reason, GetCurrentUserId()), "Credit note cancelled and reversed", "Failed to cancel credit note");

        [Http.HttpPost, Http.Route("returns/{id:int}/allocations")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> AllocateCreditNote(int id, [FromBody] SalesAllocationRequest request)
            => Run(() => _sales.AllocateCreditNoteAsync(id, request?.Allocations, GetCurrentUserId()), "Credit note applied", "Failed to apply credit note");

        #endregion

        #region Commissions

        [Http.HttpGet, Http.Route("commissions")]
        [JwtAuthentication(ErpRoles.SalesFinance)]
        public Task<IHttpActionResult> GetCommissions(int? salespersonId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null)
            => Run(() => _sales.GetCommissionsAsync(salespersonId, status, fromDate, toDate), "Commissions retrieved", "Failed to retrieve commissions");

        [Http.HttpPost, Http.Route("commissions/approve")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> ApproveCommissions([FromBody] SalesCommissionRequest request)
            => Run(() => _sales.ApproveCommissionsAsync(request?.Ids ?? new List<int>(), GetCurrentUserId()), "Commissions approved", "Failed to approve commissions");

        /// <summary>Adds approved commissions to a payroll period as "Commission" bonus entries.</summary>
        [Http.HttpPost, Http.Route("commissions/transfer")]
        [JwtAuthentication(ErpRoles.SalesManage)]
        public Task<IHttpActionResult> TransferCommissions([FromBody] SalesCommissionRequest request)
            => Run(() => _sales.TransferCommissionsToPayrollAsync(request?.Ids ?? new List<int>(), request?.PeriodId ?? 0, GetCurrentUserId()),
                   "Commissions transferred to payroll", "Failed to transfer commissions");

        #endregion
    }

    #region Request models

    public class SalesReasonRequest
    {
        public string Reason { get; set; }
    }

    public class SalesAllocationRequest
    {
        public List<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
    }

    public class SalesCommissionRequest
    {
        public List<int> Ids { get; set; } = new List<int>();
        public int PeriodId { get; set; }
    }

    #endregion
}
