using ERP.Common.Models;
using ERP.Common.Models.Sales;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    /// <summary>
    /// Sales business rules.
    ///
    /// Document flow:  Quotation -> Sales Order -> Delivery(ies) / Invoice(s) -> Payment(s); Return = credit note.
    ///
    /// Accounting (via Account > Posting Setup):
    ///   Invoice  : Dr Receivable (total)  + Dr Sales Discount (header discount)
    ///              Cr Revenue (line net, per product)  Cr Output Tax  Cr Freight
    ///   Payment  : Dr Cash/Bank (deposit account)      Cr Receivable
    ///   Return   : Dr Sales Returns (net) + Dr Output Tax   Cr Receivable
    ///   Cancelling a posted document posts a reversal journal (Account.TransactionAdjustments).
    /// </summary>
    public partial class SalesService : ISalesService
    {
        private readonly ISalesRepository _repo;
        private readonly IPostingService _posting;

        public SalesService(ISalesRepository repo, IPostingService posting)
        {
            _repo = repo;
            _posting = posting;
        }

        #region Helpers

        private static string Required(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"{field} is required.");
            return value.Trim();
        }

        private static void Range(decimal value, decimal min, decimal max, string field)
        {
            if (value < min || value > max)
                throw new InvalidOperationException($"{field} must be between {min} and {max}.");
        }

        /// <summary>
        /// Calculates line amounts and document totals.
        ///   line net   = round(qty * price, 2) - round(gross * disc% / 100, 2)
        ///   line tax   = round(net * tax% / 100, 2)
        ///   total      = subtotal - line discounts - header discount + tax + shipping
        /// (the header discount does not reduce tax).
        /// </summary>
        private static void CalculateTotals(IList<SalesDocumentLine> lines, out decimal subTotal, out decimal lineDiscount, out decimal tax)
        {
            if (lines == null || !lines.Any())
                throw new InvalidOperationException("Add at least one line.");

            int lineNo = 1;
            foreach (var l in lines)
            {
                if (l.ProductID <= 0) throw new InvalidOperationException($"Line {lineNo}: product is required.");
                if (l.Quantity <= 0) throw new InvalidOperationException($"Line {lineNo}: quantity must be greater than zero.");
                if (l.UnitPrice < 0) throw new InvalidOperationException($"Line {lineNo}: unit price can not be negative.");
                Range(l.DiscountPercent, 0, 100, $"Line {lineNo}: discount %");
                Range(l.TaxPercent, 0, 100, $"Line {lineNo}: tax %");

                l.LineNumber = lineNo++;
                var gross = Math.Round(l.Quantity * l.UnitPrice, 2);
                l.DiscountAmount = Math.Round(gross * l.DiscountPercent / 100m, 2);
                var net = gross - l.DiscountAmount;
                l.TaxAmount = Math.Round(net * l.TaxPercent / 100m, 2);
                l.LineTotal = net + l.TaxAmount;
            }

            subTotal = lines.Sum(l => Math.Round(l.Quantity * l.UnitPrice, 2));
            lineDiscount = lines.Sum(l => l.DiscountAmount);
            tax = lines.Sum(l => l.TaxAmount);
        }

        private static void ApplyTotals(SalesDocumentHeader h, IList<SalesDocumentLine> lines)
        {
            decimal sub, disc, tax;
            CalculateTotals(lines, out sub, out disc, out tax);
            if (h.HeaderDiscountAmount < 0) throw new InvalidOperationException("Discount can not be negative.");
            if (h.ShippingCharge < 0) throw new InvalidOperationException("Shipping charge can not be negative.");
            if (h.HeaderDiscountAmount > sub - disc)
                throw new InvalidOperationException("Document discount can not exceed the net amount of the lines.");

            h.SubTotal = sub;
            h.LineDiscountAmount = disc;
            h.TaxAmount = tax;
            h.HeaderDiscountAmount = Math.Round(h.HeaderDiscountAmount, 2);
            h.ShippingCharge = Math.Round(h.ShippingCharge, 2);
            h.TotalAmount = sub - disc - h.HeaderDiscountAmount + tax + h.ShippingCharge;
        }

        private async Task<Customer> RequireCustomerAsync(int customerId)
        {
            var c = await _repo.GetCustomerByIdAsync(customerId);
            if (c == null) throw new InvalidOperationException("Customer not found.");
            if (!c.IsActive) throw new InvalidOperationException($"Customer {c.CustomerName} is inactive.");
            return c;
        }

        private async Task EnsureOrgProjectAsync(SalesDocumentHeader h)
        {
            if (h.OrganizationID <= 0 || h.ProjectID <= 0)
            {
                var d = await _posting.GetDefaultOrganizationProjectAsync();
                if (h.OrganizationID <= 0) h.OrganizationID = d.OrganizationId;
                if (h.ProjectID <= 0) h.ProjectID = d.ProjectId;
            }
        }

        /// <summary>Fills product description / defaults on lines and checks the products exist and are active.</summary>
        private async Task<Dictionary<int, Product>> PrepareLinesAsync(IEnumerable<SalesDocumentLine> lines)
        {
            var list = lines.ToList();
            var products = (await _repo.GetProductsByIdsAsync(list.Select(l => l.ProductID))).ToDictionary(p => p.ProductID);
            foreach (var l in list)
            {
                Product p;
                if (!products.TryGetValue(l.ProductID, out p) || p.IsDeleted)
                    throw new InvalidOperationException($"Product {l.ProductID} not found.");
                if (string.IsNullOrWhiteSpace(l.Description)) l.Description = p.ProductName;
                if (l.Description.Length > 300) l.Description = l.Description.Substring(0, 300);
            }
            return products;
        }

        /// <summary>Blocks the document when the customer's balance plus the new amount exceeds the credit limit.</summary>
        private async Task CheckCreditLimitAsync(Customer customer, decimal newAmount)
        {
            if (customer.CreditLimit <= 0) return;
            var balance = await _repo.GetCustomerBalanceAsync(customer.CustomerID);
            if (balance + newAmount > customer.CreditLimit)
                throw new InvalidOperationException(
                    $"Credit limit exceeded for {customer.CustomerName}: balance {balance:N2} + this document {newAmount:N2} > limit {customer.CreditLimit:N2}.");
        }

        private async Task<int> ReceivableAccountAsync(Customer c)
        {
            return c.ReceivableAccountID ?? await _posting.ResolveAccountAsync(PostingKeys.SalesReceivable);
        }

        #endregion

        #region Customer groups

        public Task<IEnumerable<CustomerGroup>> GetCustomerGroupsAsync(bool activeOnly = false) { return _repo.GetCustomerGroupsAsync(activeOnly); }
        public Task<CustomerGroup> GetCustomerGroupByIdAsync(int id) { return _repo.GetCustomerGroupByIdAsync(id); }

        public Task<int> SaveCustomerGroupAsync(CustomerGroup g, Guid userId)
        {
            g.GroupName = Required(g.GroupName, "Group name");
            Range(g.DefaultDiscountPercent, 0, 100, "Default discount %");
            if (g.DefaultPaymentTermDays < 0) throw new InvalidOperationException("Payment terms can not be negative.");
            g.CreatedBy = userId; g.UpdatedBy = userId;
            return _repo.SaveCustomerGroupAsync(g);
        }

        public Task<(bool Success, string Message)> DeleteCustomerGroupAsync(int id) { return _repo.DeleteCustomerGroupAsync(id); }

        #endregion

        #region Customers

        public Task<IEnumerable<Customer>> GetCustomersAsync(string search = null, int? groupId = null, bool activeOnly = false) { return _repo.GetCustomersAsync(search, groupId, activeOnly); }
        public Task<Customer> GetCustomerByIdAsync(int id) { return _repo.GetCustomerByIdAsync(id); }

        public async Task<int> SaveCustomerAsync(Customer c, Guid userId)
        {
            c.CustomerName = Required(c.CustomerName, "Customer name");
            c.CustomerCode = string.IsNullOrWhiteSpace(c.CustomerCode) ? null : c.CustomerCode.Trim().ToUpperInvariant();
            if (c.CreditLimit < 0) throw new InvalidOperationException("Credit limit can not be negative.");
            if (c.PaymentTermDays < 0) throw new InvalidOperationException("Payment terms can not be negative.");
            if (c.CustomerCode != null && await _repo.CustomerCodeExistsAsync(c.CustomerCode, c.CustomerID))
                throw new InvalidOperationException($"Customer code {c.CustomerCode} is already used.");

            c.Addresses = (c.Addresses ?? new List<CustomerAddress>()).Where(a => !string.IsNullOrWhiteSpace(a.AddressLine1)).ToList();
            foreach (var type in new[] { "Billing", "Shipping" })
            {
                var ofType = c.Addresses.Where(a => a.AddressType == type).ToList();
                if (ofType.Any() && !ofType.Any(a => a.IsDefault)) ofType[0].IsDefault = true;
                foreach (var extra in ofType.Where(a => a.IsDefault).Skip(1)) extra.IsDefault = false;
            }
            if (c.Addresses.Any(a => a.AddressType != "Billing" && a.AddressType != "Shipping"))
                throw new InvalidOperationException("Address type must be Billing or Shipping.");

            // New customers inherit the group's payment terms when none are entered
            if (c.CustomerID == 0 && c.PaymentTermDays == 0 && c.CustomerGroupID.HasValue)
            {
                var g = await _repo.GetCustomerGroupByIdAsync(c.CustomerGroupID.Value);
                if (g != null) c.PaymentTermDays = g.DefaultPaymentTermDays;
            }

            c.CreatedBy = userId; c.UpdatedBy = userId;
            return await _repo.SaveCustomerAsync(c);
        }

        public Task<(bool Success, string Message)> DeleteCustomerAsync(int id, Guid userId) { return _repo.DeleteCustomerAsync(id, userId); }

        #endregion

        #region Products & pricing

        public Task<IEnumerable<Product>> GetProductsAsync(string search = null, bool activeOnly = false) { return _repo.GetProductsAsync(search, activeOnly); }
        public Task<Product> GetProductByIdAsync(int id) { return _repo.GetProductByIdAsync(id); }

        public async Task<int> SaveProductAsync(Product p, Guid userId)
        {
            p.ProductName = Required(p.ProductName, "Product name");
            p.ProductCode = string.IsNullOrWhiteSpace(p.ProductCode) ? null : p.ProductCode.Trim().ToUpperInvariant();
            if (p.ProductType != "Goods" && p.ProductType != "Service") throw new InvalidOperationException("Product type must be Goods or Service.");
            if (p.UnitPrice < 0) throw new InvalidOperationException("Unit price can not be negative.");
            Range(p.TaxPercent, 0, 100, "Tax %");
            if (string.IsNullOrWhiteSpace(p.UnitOfMeasure)) p.UnitOfMeasure = "Pcs";
            if (p.ProductCode != null && await _repo.ProductCodeExistsAsync(p.ProductCode, p.ProductID))
                throw new InvalidOperationException($"Product code {p.ProductCode} is already used.");
            p.CreatedBy = userId; p.UpdatedBy = userId;
            return await _repo.SaveProductAsync(p);
        }

        public Task<(bool Success, string Message)> DeleteProductAsync(int id, Guid userId) { return _repo.DeleteProductAsync(id, userId); }

        public Task<IEnumerable<SalesPrice>> GetSalesPricesAsync(int? productId = null) { return _repo.GetSalesPricesAsync(productId); }

        public Task<int> SaveSalesPriceAsync(SalesPrice sp, Guid userId)
        {
            if (sp.ProductID <= 0) throw new InvalidOperationException("Product is required.");
            if (sp.CustomerID.HasValue && sp.CustomerGroupID.HasValue)
                throw new InvalidOperationException("A rule applies to a customer OR a customer group, not both.");
            if (!sp.UnitPrice.HasValue && sp.DiscountPercent <= 0)
                throw new InvalidOperationException("Enter a special price and/or a discount %.");
            if (sp.UnitPrice.HasValue && sp.UnitPrice < 0) throw new InvalidOperationException("Price can not be negative.");
            Range(sp.DiscountPercent, 0, 100, "Discount %");
            if (sp.MinQuantity < 0) throw new InvalidOperationException("Minimum quantity can not be negative.");
            if (sp.EffectiveFrom == default(DateTime)) sp.EffectiveFrom = DateTime.Today;
            if (sp.EffectiveTo.HasValue && sp.EffectiveTo < sp.EffectiveFrom) throw new InvalidOperationException("Effective to must be after effective from.");
            sp.CreatedBy = userId;
            return _repo.SaveSalesPriceAsync(sp);
        }

        public Task<bool> DeleteSalesPriceAsync(int id) { return _repo.DeleteSalesPriceAsync(id); }

        /// <summary>
        /// Price resolution: the most specific rule wins (customer > group > everyone), then the highest
        /// minimum quantity, then the latest effective date. Without a rule the list price is used with the
        /// customer group's default discount.
        /// </summary>
        public async Task<PriceQuote> GetPriceAsync(int productId, int? customerId, decimal quantity, DateTime? date = null)
        {
            var product = await _repo.GetProductByIdAsync(productId);
            if (product == null) throw new InvalidOperationException("Product not found.");

            Customer customer = customerId.HasValue && customerId > 0 ? await _repo.GetCustomerByIdAsync(customerId.Value) : null;
            var rules = await _repo.GetApplicablePriceRulesAsync(productId, customer?.CustomerID, customer?.CustomerGroupID, quantity <= 0 ? 1 : quantity, date ?? DateTime.Today);

            var best = rules
                .OrderByDescending(r => r.CustomerID.HasValue ? 3 : r.CustomerGroupID.HasValue ? 2 : 1)
                .ThenByDescending(r => r.MinQuantity)
                .ThenByDescending(r => r.EffectiveFrom)
                .FirstOrDefault();

            var quote = new PriceQuote
            {
                ProductID = product.ProductID,
                ProductCode = product.ProductCode,
                ProductName = product.ProductName,
                UnitOfMeasure = product.UnitOfMeasure,
                ListPrice = product.UnitPrice,
                UnitPrice = product.UnitPrice,
                TaxPercent = product.TaxPercent,
                Source = "List price"
            };

            if (best != null)
            {
                quote.UnitPrice = best.UnitPrice ?? product.UnitPrice;
                quote.DiscountPercent = best.DiscountPercent;
                quote.Source = best.CustomerID.HasValue ? "Customer price" : best.CustomerGroupID.HasValue ? "Group price" : "General price";
            }
            else if (customer != null && customer.GroupDiscountPercent > 0)
            {
                quote.DiscountPercent = customer.GroupDiscountPercent;
                quote.Source = "Group discount";
            }
            return quote;
        }

        #endregion

        #region Salespersons

        public Task<IEnumerable<Salesperson>> GetSalespersonsAsync(bool activeOnly = false) { return _repo.GetSalespersonsAsync(activeOnly); }

        public Task<int> SaveSalespersonAsync(Salesperson s, Guid userId)
        {
            if (s.SalespersonID == 0 && s.EmployeeID <= 0) throw new InvalidOperationException("Employee is required.");
            Range(s.CommissionPercent, 0, 100, "Commission %");
            if (s.MonthlyTarget < 0) throw new InvalidOperationException("Target can not be negative.");
            s.CreatedBy = userId; s.UpdatedBy = userId;
            return _repo.SaveSalespersonAsync(s);
        }

        #endregion
    }
}
