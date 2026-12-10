using ERP.Common.Models;
using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    /// <summary>Quotation, order, delivery, invoice, payment and return workflows.</summary>
    public partial class SalesService
    {
        #region Quotations

        public Task<IEnumerable<SalesQuotation>> GetQuotationsAsync(SalesDocumentFilter filter) { return _repo.GetQuotationsAsync(filter); }
        public Task<SalesQuotation> GetQuotationByIdAsync(int id) { return _repo.GetQuotationByIdAsync(id); }

        public async Task<int> SaveQuotationAsync(SalesQuotation q, Guid userId)
        {
            await RequireCustomerAsync(q.CustomerID);
            await EnsureOrgProjectAsync(q);
            if (q.QuotationDate == default(DateTime)) q.QuotationDate = DateTime.Today;
            if (q.ValidUntil.HasValue && q.ValidUntil < q.QuotationDate) throw new InvalidOperationException("Valid until must be on or after the quotation date.");
            await PrepareLinesAsync(q.Lines);
            ApplyTotals(q, q.Lines.Cast<SalesDocumentLine>().ToList());
            q.CreatedBy = userId; q.UpdatedBy = userId;
            return await _repo.SaveQuotationAsync(q);
        }

        public async Task<bool> ChangeQuotationStatusAsync(int id, string action, Guid userId)
        {
            string to; string[] from;
            switch ((action ?? "").ToLowerInvariant())
            {
                case "send": to = "Sent"; from = new[] { "Draft" }; break;
                case "accept": to = "Accepted"; from = new[] { "Draft", "Sent" }; break;
                case "reject": to = "Rejected"; from = new[] { "Draft", "Sent" }; break;
                case "cancel": to = "Cancelled"; from = new[] { "Draft", "Sent", "Accepted" }; break;
                case "reopen": to = "Draft"; from = new[] { "Sent", "Rejected" }; break;
                default: throw new InvalidOperationException("Unknown action.");
            }
            if (to == "Accepted")
            {
                var q = await _repo.GetQuotationByIdAsync(id);
                if (q != null && q.IsExpired) throw new InvalidOperationException("The quotation has expired. Update the validity date first.");
            }
            var ok = await _repo.SetQuotationStatusAsync(id, to, from, userId);
            if (!ok) throw new InvalidOperationException($"The quotation can not be changed to {to} from its current status.");
            return true;
        }

        public async Task<int> ConvertQuotationToOrderAsync(int quotationId, Guid userId)
        {
            var q = await _repo.GetQuotationByIdAsync(quotationId);
            if (q == null) throw new InvalidOperationException("Quotation not found.");
            if (q.IsExpired) throw new InvalidOperationException("The quotation has expired.");
            await RequireCustomerAsync(q.CustomerID);

            var order = new SalesOrder
            {
                OrderDate = DateTime.Today,
                CustomerID = q.CustomerID,
                QuotationID = q.QuotationID,
                SalespersonID = q.SalespersonID,
                OrganizationID = q.OrganizationID,
                ProjectID = q.ProjectID,
                HeaderDiscountAmount = q.HeaderDiscountAmount,
                ShippingCharge = q.ShippingCharge,
                Notes = q.Notes,
                CreatedBy = userId,
                Lines = q.Lines.Select(l => new SalesOrderLine
                {
                    ProductID = l.ProductID,
                    Description = l.Description,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    DiscountPercent = l.DiscountPercent,
                    TaxPercent = l.TaxPercent
                }).ToList()
            };
            ApplyTotals(order, order.Lines.Cast<SalesDocumentLine>().ToList());
            return await _repo.ConvertQuotationToOrderAsync(quotationId, order);
        }

        #endregion

        #region Orders

        public Task<IEnumerable<SalesOrder>> GetOrdersAsync(SalesDocumentFilter filter) { return _repo.GetOrdersAsync(filter); }
        public Task<SalesOrder> GetOrderByIdAsync(int id) { return _repo.GetOrderByIdAsync(id); }

        public async Task<int> SaveOrderAsync(SalesOrder o, Guid userId)
        {
            var customer = await RequireCustomerAsync(o.CustomerID);
            await EnsureOrgProjectAsync(o);
            if (o.OrderDate == default(DateTime)) o.OrderDate = DateTime.Today;
            if (o.ExpectedDeliveryDate.HasValue && o.ExpectedDeliveryDate < o.OrderDate)
                throw new InvalidOperationException("Expected delivery date must be on or after the order date.");
            if (o.ShippingAddressID.HasValue && !customer.Addresses.Any(a => a.AddressID == o.ShippingAddressID))
                throw new InvalidOperationException("The shipping address does not belong to the customer.");
            await PrepareLinesAsync(o.Lines);
            ApplyTotals(o, o.Lines.Cast<SalesDocumentLine>().ToList());
            o.CreatedBy = userId; o.UpdatedBy = userId;
            return await _repo.SaveOrderAsync(o);
        }

        public async Task<bool> ChangeOrderStatusAsync(int id, string action, Guid userId)
        {
            var order = await _repo.GetOrderByIdAsync(id);
            if (order == null) throw new InvalidOperationException("Sales order not found.");

            string to; string[] from;
            switch ((action ?? "").ToLowerInvariant())
            {
                case "confirm":
                    var customer = await RequireCustomerAsync(order.CustomerID);
                    await CheckCreditLimitAsync(customer, order.TotalAmount);
                    to = "Confirmed"; from = new[] { "Draft" }; break;
                case "cancel": to = "Cancelled"; from = new[] { "Draft", "Confirmed" }; break;
                case "close": to = "Closed"; from = new[] { "Confirmed" }; break;       // short-close: remaining quantities will not be fulfilled
                case "reopen": to = "Confirmed"; from = new[] { "Closed" }; break;
                case "draft": to = "Draft"; from = new[] { "Confirmed" }; break;
                default: throw new InvalidOperationException("Unknown action.");
            }

            if (to == "Draft" && order.Lines.Any(l => l.DeliveredQuantity > 0 || l.InvoicedQuantity > 0))
                throw new InvalidOperationException("The order has deliveries or invoices and can not go back to draft.");

            var ok = await _repo.SetOrderStatusAsync(id, to, from, userId);
            if (!ok)
                throw new InvalidOperationException(to == "Cancelled"
                    ? "The order can not be cancelled (it is already delivered / invoiced or not open)."
                    : $"The order can not be changed to {to} from {order.Status}.");
            return true;
        }

        #endregion

        #region Deliveries

        public Task<IEnumerable<Delivery>> GetDeliveriesAsync(SalesDocumentFilter filter, int? salesOrderId = null) { return _repo.GetDeliveriesAsync(filter, salesOrderId); }
        public Task<Delivery> GetDeliveryByIdAsync(int id) { return _repo.GetDeliveryByIdAsync(id); }

        public async Task<int> CreateDeliveryAsync(Delivery d, Guid userId)
        {
            var order = await _repo.GetOrderByIdAsync(d.SalesOrderID);
            if (order == null) throw new InvalidOperationException("Sales order not found.");
            if (order.Status != "Confirmed") throw new InvalidOperationException("Only confirmed orders can be delivered.");
            if (d.DeliveryDate == default(DateTime)) d.DeliveryDate = DateTime.Today;
            if (d.DeliveryDate.Date < order.OrderDate.Date) throw new InvalidOperationException("Delivery date can not be before the order date.");

            // one line per order line, only positive quantities on order lines of this order
            d.Lines = (d.Lines ?? new List<DeliveryLine>())
                .Where(l => l.Quantity > 0)
                .GroupBy(l => l.SalesOrderDetailID)
                .Select(g => new DeliveryLine { SalesOrderDetailID = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();
            if (!d.Lines.Any()) throw new InvalidOperationException("Enter a quantity for at least one line.");

            foreach (var l in d.Lines)
            {
                var ol = order.Lines.FirstOrDefault(x => x.SalesOrderDetailID == l.SalesOrderDetailID);
                if (ol == null) throw new InvalidOperationException("A delivery line does not belong to this order.");
                if (l.Quantity > ol.RemainingToDeliver)
                    throw new InvalidOperationException($"{ol.ProductName}: delivery {l.Quantity:0.###} exceeds remaining {ol.RemainingToDeliver:0.###}.");
            }

            if (string.IsNullOrWhiteSpace(d.ShippingAddress) && order.ShippingAddressID.HasValue)
            {
                var customer = await _repo.GetCustomerByIdAsync(order.CustomerID);
                d.ShippingAddress = customer?.Addresses.FirstOrDefault(a => a.AddressID == order.ShippingAddressID)?.FullAddress;
            }

            d.CreatedBy = userId;
            return await _repo.CreateDeliveryAsync(d);
        }

        public async Task<bool> CancelDeliveryAsync(int id, Guid userId)
        {
            var ok = await _repo.CancelDeliveryAsync(id, userId);
            if (!ok) throw new InvalidOperationException("Only an active delivery can be cancelled.");
            return true;
        }

        #endregion

        #region Invoices

        public Task<IEnumerable<SalesInvoice>> GetInvoicesAsync(SalesDocumentFilter filter) { return _repo.GetInvoicesAsync(filter); }
        public Task<SalesInvoice> GetInvoiceByIdAsync(int id) { return _repo.GetInvoiceByIdAsync(id); }
        public Task<IEnumerable<InvoiceOutstanding>> GetOutstandingInvoicesAsync(int? customerId) { return _repo.GetOutstandingInvoicesAsync(customerId); }

        /// <summary>Prepares (does not save) a draft invoice with the quantities still to be invoiced on an order.</summary>
        public async Task<SalesInvoice> BuildInvoiceFromOrderAsync(int salesOrderId)
        {
            var o = await _repo.GetOrderByIdAsync(salesOrderId);
            if (o == null) throw new InvalidOperationException("Sales order not found.");
            if (o.Status != "Confirmed") throw new InvalidOperationException("Only confirmed orders can be invoiced.");
            var customer = await _repo.GetCustomerByIdAsync(o.CustomerID);

            var lines = o.Lines.Where(l => l.RemainingToInvoice > 0).Select(l => new SalesInvoiceLine
            {
                SalesOrderDetailID = l.SalesOrderDetailID,
                ProductID = l.ProductID,
                ProductCode = l.ProductCode,
                ProductName = l.ProductName,
                UnitOfMeasure = l.UnitOfMeasure,
                Description = l.Description,
                Quantity = l.RemainingToInvoice,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscountPercent,
                TaxPercent = l.TaxPercent
            }).ToList();
            if (!lines.Any()) throw new InvalidOperationException("Everything on this order is already invoiced.");

            bool firstInvoice = o.Lines.All(l => l.InvoicedQuantity == 0);
            var inv = new SalesInvoice
            {
                InvoiceDate = DateTime.Today,
                DueDate = DateTime.Today.AddDays(customer?.PaymentTermDays ?? 0),
                CustomerID = o.CustomerID,
                CustomerName = o.CustomerName,
                SalesOrderID = o.SalesOrderID,
                OrderNumber = o.OrderNumber,
                SalespersonID = o.SalespersonID,
                OrganizationID = o.OrganizationID,
                ProjectID = o.ProjectID,
                CustomerPONumber = o.CustomerPONumber,
                BillingAddress = customer?.Addresses.FirstOrDefault(a => a.AddressType == "Billing" && a.IsDefault)?.FullAddress,
                // order level discount / shipping are charged on the first invoice only
                HeaderDiscountAmount = firstInvoice ? o.HeaderDiscountAmount : 0,
                ShippingCharge = firstInvoice ? o.ShippingCharge : 0,
                Notes = o.Notes,
                Lines = lines
            };
            ApplyTotals(inv, inv.Lines.Cast<SalesDocumentLine>().ToList());
            return inv;
        }

        public async Task<int> SaveInvoiceAsync(SalesInvoice inv, Guid userId)
        {
            var customer = await RequireCustomerAsync(inv.CustomerID);
            await EnsureOrgProjectAsync(inv);
            if (inv.InvoiceDate == default(DateTime)) inv.InvoiceDate = DateTime.Today;
            if (inv.DueDate == default(DateTime)) inv.DueDate = inv.InvoiceDate.AddDays(customer.PaymentTermDays);
            if (inv.DueDate < inv.InvoiceDate) throw new InvalidOperationException("Due date can not be before the invoice date.");
            if (string.IsNullOrWhiteSpace(inv.BillingAddress))
                inv.BillingAddress = customer.Addresses.FirstOrDefault(a => a.AddressType == "Billing" && a.IsDefault)?.FullAddress;

            if (inv.SalesOrderID.HasValue)
            {
                var o = await _repo.GetOrderByIdAsync(inv.SalesOrderID.Value);
                if (o == null) throw new InvalidOperationException("Sales order not found.");
                if (o.CustomerID != inv.CustomerID) throw new InvalidOperationException("The sales order belongs to another customer.");
                if (o.Status != "Confirmed") throw new InvalidOperationException("Only confirmed orders can be invoiced.");
                foreach (var g in inv.Lines.Where(l => l.SalesOrderDetailID.HasValue).GroupBy(l => l.SalesOrderDetailID.Value))
                {
                    var ol = o.Lines.FirstOrDefault(x => x.SalesOrderDetailID == g.Key);
                    if (ol == null) throw new InvalidOperationException("An invoice line does not belong to the selected order.");
                    if (g.Sum(x => x.Quantity) > ol.RemainingToInvoice)
                        throw new InvalidOperationException($"{ol.ProductName}: invoiced quantity exceeds the {ol.RemainingToInvoice:0.###} remaining on the order.");
                    foreach (var l in g) l.ProductID = ol.ProductID;
                }
            }
            else
            {
                foreach (var l in inv.Lines) l.SalesOrderDetailID = null;
            }

            var products = await PrepareLinesAsync(inv.Lines);
            foreach (var l in inv.Lines)
                l.RevenueAccountID = products[l.ProductID].RevenueAccountID;

            ApplyTotals(inv, inv.Lines.Cast<SalesDocumentLine>().ToList());
            inv.CreatedBy = userId; inv.UpdatedBy = userId;
            return await _repo.SaveInvoiceAsync(inv);
        }

        public async Task<bool> DeleteDraftInvoiceAsync(int id)
        {
            var ok = await _repo.DeleteDraftInvoiceAsync(id);
            if (!ok) throw new InvalidOperationException("Only draft invoices can be deleted. Cancel posted invoices instead.");
            return true;
        }

        /// <summary>Posts a draft invoice to the ledger after a credit limit check.</summary>
        public async Task<long> PostInvoiceAsync(int invoiceId, Guid userId)
        {
            var inv = await _repo.GetInvoiceByIdAsync(invoiceId);
            if (inv == null) throw new InvalidOperationException("Invoice not found.");
            if (inv.Status != "Draft") throw new InvalidOperationException("Only draft invoices can be posted.");
            if (inv.TotalAmount <= 0) throw new InvalidOperationException("The invoice total must be greater than zero.");

            var customer = await RequireCustomerAsync(inv.CustomerID);
            await CheckCreditLimitAsync(customer, inv.TotalAmount);

            var receivable = await ReceivableAccountAsync(customer);
            var defaultRevenue = await _posting.TryResolveAccountAsync(PostingKeys.SalesRevenue);

            var lines = new List<JournalLine> { new JournalLine(receivable, inv.TotalAmount, 0) };

            foreach (var l in inv.Lines)
            {
                var revenue = l.RevenueAccountID ?? defaultRevenue
                              ?? await _posting.ResolveAccountAsync(PostingKeys.SalesRevenue); // throws a clear message
                lines.Add(new JournalLine(revenue, 0, l.NetAmount));
            }
            if (inv.TaxAmount > 0)
                lines.Add(new JournalLine(await _posting.ResolveAccountAsync(PostingKeys.SalesTaxOutput), 0, inv.TaxAmount));
            if (inv.ShippingCharge > 0)
                lines.Add(new JournalLine(await _posting.ResolveAccountAsync(PostingKeys.SalesFreight), 0, inv.ShippingCharge));
            if (inv.HeaderDiscountAmount > 0)
                lines.Add(new JournalLine(await _posting.ResolveAccountAsync(PostingKeys.SalesDiscount), inv.HeaderDiscountAmount, 0));

            var journal = new JournalPostingRequest
            {
                OrganizationID = inv.OrganizationID,
                ProjectID = inv.ProjectID,
                TransactionDate = inv.InvoiceDate,
                ReferenceNumber = inv.InvoiceNumber,
                Description = $"Sales invoice {inv.InvoiceNumber} - {customer.CustomerName}",
                CreatedBy = userId,
                Lines = lines
            };

            return await _repo.PostInvoiceAsync(invoiceId, journal, userId);
        }

        public async Task<bool> CancelInvoiceAsync(int invoiceId, string reason, Guid userId)
        {
            Required(reason, "Cancellation reason");
            return await _repo.CancelInvoiceAsync(invoiceId, reason.Trim(), userId);
        }

        #endregion

        #region Payments

        public Task<IEnumerable<CustomerPayment>> GetPaymentsAsync(SalesDocumentFilter filter) { return _repo.GetPaymentsAsync(filter); }
        public Task<CustomerPayment> GetPaymentByIdAsync(int id) { return _repo.GetPaymentByIdAsync(id); }

        private static readonly string[] PaymentMethods = { "Cash", "Bank", "Cheque", "Card", "MobileBanking" };

        /// <summary>Records a customer receipt, posts Dr Cash/Bank / Cr Receivable and applies it to invoices.</summary>
        public async Task<int> ReceivePaymentAsync(CustomerPayment p, Guid userId)
        {
            var customer = await RequireCustomerAsync(p.CustomerID);
            if (p.Amount <= 0) throw new InvalidOperationException("Amount must be greater than zero.");
            p.Amount = Math.Round(p.Amount, 2);
            if (!PaymentMethods.Contains(p.PaymentMethod)) throw new InvalidOperationException("Invalid payment method.");
            if (p.PaymentMethod == "Cheque" && string.IsNullOrWhiteSpace(p.ChequeNumber)) throw new InvalidOperationException("Cheque number is required.");
            if (p.PaymentDate == default(DateTime)) p.PaymentDate = DateTime.Today;
            if (p.PaymentDate.Date > DateTime.Today) throw new InvalidOperationException("Payment date can not be in the future.");

            p.Allocations = (p.Allocations ?? new List<PaymentAllocation>()).Where(a => a.Amount > 0).ToList();
            if (p.Allocations.Sum(a => a.Amount) > p.Amount)
                throw new InvalidOperationException("Allocated amount exceeds the payment amount.");

            if (p.DepositAccountID <= 0)
                p.DepositAccountID = await _posting.ResolveAccountAsync(PostingKeys.SalesDepositAccount);

            if (p.OrganizationID <= 0 || p.ProjectID <= 0)
            {
                var d = await _posting.GetDefaultOrganizationProjectAsync();
                if (p.OrganizationID <= 0) p.OrganizationID = d.OrganizationId;
                if (p.ProjectID <= 0) p.ProjectID = d.ProjectId;
            }

            var receivable = await ReceivableAccountAsync(customer);
            var journal = new JournalPostingRequest
            {
                OrganizationID = p.OrganizationID,
                ProjectID = p.ProjectID,
                TransactionDate = p.PaymentDate,
                Description = $"Customer payment - {customer.CustomerName} ({p.PaymentMethod}{(string.IsNullOrWhiteSpace(p.ReferenceNumber) ? "" : " " + p.ReferenceNumber)})",
                CreatedBy = userId,
                Lines = new List<JournalLine>
                {
                    new JournalLine(p.DepositAccountID, p.Amount, 0),
                    new JournalLine(receivable, 0, p.Amount)
                }
            };

            p.CreatedBy = userId;
            return await _repo.CreatePaymentAsync(p, journal);
        }

        public async Task<bool> AllocatePaymentAsync(int paymentId, List<PaymentAllocation> allocations, Guid userId)
        {
            allocations = (allocations ?? new List<PaymentAllocation>()).Where(a => a.Amount > 0).ToList();
            if (!allocations.Any()) throw new InvalidOperationException("Enter an amount for at least one invoice.");
            return await _repo.AllocatePaymentAsync(paymentId, allocations, userId);
        }

        public async Task<bool> CancelPaymentAsync(int paymentId, string reason, Guid userId)
        {
            Required(reason, "Cancellation reason");
            return await _repo.CancelPaymentAsync(paymentId, reason.Trim(), userId);
        }

        #endregion

        #region Returns / credit notes

        public Task<IEnumerable<SalesReturn>> GetReturnsAsync(SalesDocumentFilter filter) { return _repo.GetReturnsAsync(filter); }
        public Task<SalesReturn> GetReturnByIdAsync(int id) { return _repo.GetReturnByIdAsync(id); }

        public async Task<SalesReturn> BuildReturnFromInvoiceAsync(int invoiceId)
        {
            var inv = await _repo.GetInvoiceByIdAsync(invoiceId);
            if (inv == null) throw new InvalidOperationException("Invoice not found.");
            if (inv.Status == "Draft" || inv.Status == "Cancelled") throw new InvalidOperationException("Returns can only be created for posted invoices.");

            var lines = (await _repo.GetReturnableInvoiceLinesAsync(invoiceId, null))
                .Where(l => l.Quantity - l.ReturnedQuantity > 0)
                .Select(l => new SalesReturnLine
                {
                    InvoiceDetailID = l.InvoiceDetailID,
                    ProductID = l.ProductID,
                    ProductCode = l.ProductCode,
                    ProductName = l.ProductName,
                    UnitOfMeasure = l.UnitOfMeasure,
                    Description = l.Description,
                    Quantity = l.Quantity - l.ReturnedQuantity,
                    UnitPrice = l.UnitPrice,
                    DiscountPercent = l.DiscountPercent,
                    TaxPercent = l.TaxPercent
                }).ToList();

            return new SalesReturn
            {
                ReturnDate = DateTime.Today,
                CustomerID = inv.CustomerID,
                CustomerName = inv.CustomerName,
                InvoiceID = inv.InvoiceID,
                InvoiceNumber = inv.InvoiceNumber,
                OrganizationID = inv.OrganizationID,
                ProjectID = inv.ProjectID,
                Lines = lines
            };
        }

        public async Task<int> SaveReturnAsync(SalesReturn r, Guid userId)
        {
            await RequireCustomerAsync(r.CustomerID);
            if (r.ReturnType != "GoodsReturn" && r.ReturnType != "PriceAdjustment")
                throw new InvalidOperationException("Return type must be GoodsReturn or PriceAdjustment.");
            if (r.ReturnDate == default(DateTime)) r.ReturnDate = DateTime.Today;

            if (r.OrganizationID <= 0 || r.ProjectID <= 0)
            {
                var d = await _posting.GetDefaultOrganizationProjectAsync();
                if (r.OrganizationID <= 0) r.OrganizationID = d.OrganizationId;
                if (r.ProjectID <= 0) r.ProjectID = d.ProjectId;
            }

            if (r.InvoiceID.HasValue)
            {
                var inv = await _repo.GetInvoiceByIdAsync(r.InvoiceID.Value);
                if (inv == null) throw new InvalidOperationException("Invoice not found.");
                if (inv.CustomerID != r.CustomerID) throw new InvalidOperationException("The invoice belongs to another customer.");
                if (inv.Status == "Draft" || inv.Status == "Cancelled") throw new InvalidOperationException("Returns can only reference posted invoices.");
                if (r.ReturnDate.Date < inv.InvoiceDate.Date) throw new InvalidOperationException("Return date can not be before the invoice date.");

                var returnable = (await _repo.GetReturnableInvoiceLinesAsync(inv.InvoiceID, r.SalesReturnID == 0 ? (int?)null : r.SalesReturnID))
                    .ToDictionary(l => l.InvoiceDetailID);
                foreach (var g in r.Lines.Where(l => l.InvoiceDetailID.HasValue).GroupBy(l => l.InvoiceDetailID.Value))
                {
                    SalesInvoiceLine il;
                    if (!returnable.TryGetValue(g.Key, out il)) throw new InvalidOperationException("A return line does not belong to the invoice.");
                    if (r.ReturnType == "GoodsReturn" && g.Sum(x => x.Quantity) > il.Quantity - il.ReturnedQuantity)
                        throw new InvalidOperationException($"{il.ProductName}: return quantity exceeds the {il.Quantity - il.ReturnedQuantity:0.###} still returnable.");
                    foreach (var l in g)
                    {
                        // price, discount and tax always come from the original invoice line
                        l.ProductID = il.ProductID;
                        l.DiscountPercent = il.DiscountPercent;
                        l.TaxPercent = il.TaxPercent;
                        if (r.ReturnType == "GoodsReturn") l.UnitPrice = il.UnitPrice;
                        else if (l.UnitPrice > il.UnitPrice) throw new InvalidOperationException($"{il.ProductName}: price adjustment can not exceed the invoiced price.");
                    }
                }
            }
            else
            {
                foreach (var l in r.Lines) l.InvoiceDetailID = null;
            }

            await PrepareLinesAsync(r.Lines);
            decimal sub, disc, tax;
            CalculateTotals(r.Lines.Cast<SalesDocumentLine>().ToList(), out sub, out disc, out tax);
            r.SubTotal = sub;
            r.LineDiscountAmount = disc;
            r.TaxAmount = tax;
            r.TotalAmount = sub - disc + tax;
            if (r.TotalAmount <= 0) throw new InvalidOperationException("The credit note total must be greater than zero.");

            r.CreatedBy = userId; r.UpdatedBy = userId;
            return await _repo.SaveReturnAsync(r);
        }

        public async Task<bool> DeleteDraftReturnAsync(int id)
        {
            var ok = await _repo.DeleteDraftReturnAsync(id);
            if (!ok) throw new InvalidOperationException("Only draft returns can be deleted.");
            return true;
        }

        public async Task<long> PostReturnAsync(int returnId, Guid userId)
        {
            var r = await _repo.GetReturnByIdAsync(returnId);
            if (r == null) throw new InvalidOperationException("Return not found.");
            if (r.Status != "Draft") throw new InvalidOperationException("Only draft returns can be posted.");
            var customer = await RequireCustomerAsync(r.CustomerID);

            var net = r.TotalAmount - r.TaxAmount;
            var lines = new List<JournalLine>
            {
                new JournalLine(await _posting.ResolveAccountAsync(PostingKeys.SalesReturns), net, 0),
                new JournalLine(await ReceivableAccountAsync(customer), 0, r.TotalAmount)
            };
            if (r.TaxAmount > 0)
                lines.Add(new JournalLine(await _posting.ResolveAccountAsync(PostingKeys.SalesTaxOutput), r.TaxAmount, 0));

            var journal = new JournalPostingRequest
            {
                OrganizationID = r.OrganizationID,
                ProjectID = r.ProjectID,
                TransactionDate = r.ReturnDate,
                ReferenceNumber = r.ReturnNumber,
                Description = $"Credit note {r.ReturnNumber} - {customer.CustomerName}{(r.InvoiceNumber != null ? " / " + r.InvoiceNumber : "")}",
                CreatedBy = userId,
                Lines = lines
            };
            return await _repo.PostReturnAsync(returnId, journal, userId);
        }

        public async Task<bool> CancelReturnAsync(int returnId, string reason, Guid userId)
        {
            Required(reason, "Cancellation reason");
            return await _repo.CancelReturnAsync(returnId, reason.Trim(), userId);
        }

        public async Task<bool> AllocateCreditNoteAsync(int returnId, List<PaymentAllocation> allocations, Guid userId)
        {
            allocations = (allocations ?? new List<PaymentAllocation>()).Where(a => a.Amount > 0).ToList();
            if (!allocations.Any()) throw new InvalidOperationException("Enter an amount for at least one invoice.");
            return await _repo.AllocateCreditNoteAsync(returnId, allocations, userId);
        }

        #endregion

        #region Commissions

        public Task<IEnumerable<SalesCommission>> GetCommissionsAsync(int? salespersonId, string status, DateTime? fromDate, DateTime? toDate)
        {
            return _repo.GetCommissionsAsync(salespersonId, status, fromDate, toDate);
        }

        public Task<int> ApproveCommissionsAsync(List<int> commissionIds, Guid userId)
        {
            return _repo.ApproveCommissionsAsync(commissionIds, userId);
        }

        public Task<int> TransferCommissionsToPayrollAsync(List<int> commissionIds, int payrollPeriodId, Guid userId)
        {
            if (payrollPeriodId <= 0) throw new InvalidOperationException("Select a payroll period.");
            return _repo.TransferCommissionsToPayrollAsync(commissionIds, payrollPeriodId, userId);
        }

        #endregion

        #region Reports

        public async Task<CustomerStatement> GetCustomerStatementAsync(int customerId, DateTime fromDate, DateTime toDate)
        {
            if (toDate < fromDate) throw new InvalidOperationException("To date can not be before from date.");
            var customer = await _repo.GetCustomerByIdAsync(customerId);
            if (customer == null) throw new InvalidOperationException("Customer not found.");
            var statement = await _repo.GetCustomerStatementAsync(customerId, fromDate, toDate);
            statement.Customer = customer;
            return statement;
        }

        public Task<IEnumerable<CustomerAgingRow>> GetCustomerAgingAsync() { return _repo.GetCustomerAgingAsync(); }

        public Task<IEnumerable<SalesSummaryRow>> GetSalesSummaryAsync(DateTime fromDate, DateTime toDate, string groupBy)
        {
            if (toDate < fromDate) throw new InvalidOperationException("To date can not be before from date.");
            return _repo.GetSalesSummaryAsync(fromDate, toDate, groupBy);
        }

        public Task<SalesDashboard> GetDashboardAsync() { return _repo.GetDashboardAsync(); }

        #endregion
    }
}
