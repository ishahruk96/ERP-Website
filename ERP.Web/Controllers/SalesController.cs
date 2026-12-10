using ERP.Common.Models.Sales;
using ERP.Common.Security;
using ERP.Web.Filters;
using ERP.Service.Interfaces;
using log4net;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace ERP.Web.Controllers
{
    /// <summary>
    /// Sales module: customers, products & pricing, quotations, orders, deliveries, invoices,
    /// payments, credit notes, commissions and reports. Pages are rendered by views that call the
    /// JSON actions below (same pattern as the HR / Payroll screens).
    /// </summary>
    /// <remarks>
    /// Phase 3 (decision D1): pages / documents = SalesView, data entry = SalesEntry (includes the User role),
    /// posting, payments, deliveries, master data, prices and commissions = SalesManage, financial figures
    /// (sales dashboard, payments, commissions, statements, aging, summary) = SalesFinance.
    /// </remarks>
    [CustomAuthorize(ErpRoles.SalesView)]
    [WriteAuthorize(ErpRoles.SalesEntry)]
    public class SalesController : BaseController
    {
        private readonly ISalesService _sales;
        private readonly IAccountService _accountService;
        private readonly IPayrollService _payrollService;
        private readonly IHRService _hrService;
        private new readonly ILog _logger;

        public SalesController(ISalesService sales, IAccountService accountService, IPayrollService payrollService, IHRService hrService, ILog logger)
        {
            _sales = sales;
            _accountService = accountService;
            _payrollService = payrollService;
            _hrService = hrService;
            _logger = logger;
        }

        #region Helpers

        private JsonResult Ok(object data = null, string message = null)
        {
            return new JsonResult { Data = new { success = true, data, message }, JsonRequestBehavior = JsonRequestBehavior.AllowGet, MaxJsonLength = int.MaxValue };
        }

        private JsonResult Fail(Exception ex, string context)
        {
            if (ex is InvalidOperationException || ex is ArgumentException)
                _logger.Warn($"{context}: {ex.Message}");
            else
                _logger.Error(context, ex);
            return new JsonResult { Data = new { success = false, message = ERP.Web.Filters.SafeError.Message(ex) }, JsonRequestBehavior = JsonRequestBehavior.AllowGet };
        }

        private static SalesDocumentFilter Filter(int? customerId, string status, DateTime? fromDate, DateTime? toDate, string search)
        {
            return new SalesDocumentFilter { CustomerID = customerId, Status = status, FromDate = fromDate, ToDate = toDate, Search = search };
        }

        #endregion

        #region Pages

        [CustomAuthorize(ErpRoles.SalesFinance)]
        public ActionResult Index() { return View(); }
        public ActionResult Customers() { return View(); }
        public ActionResult CustomerGroups() { return View(); }
        public ActionResult Products() { return View(); }
        public ActionResult PriceRules() { return View(); }
        public ActionResult Salespersons() { return View(); }
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public ActionResult Payments() { return View(); }
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public ActionResult Commissions() { return View(); }
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public ActionResult Reports() { return View(); }

        public ActionResult Quotations() { ViewBag.DocType = "quotation"; return View("DocumentList"); }
        public ActionResult Orders() { ViewBag.DocType = "order"; return View("DocumentList"); }
        public ActionResult Invoices() { ViewBag.DocType = "invoice"; return View("DocumentList"); }
        public ActionResult Returns() { ViewBag.DocType = "return"; return View("DocumentList"); }
        public ActionResult Deliveries() { ViewBag.DocType = "delivery"; return View("DocumentList"); }

        /// <summary>Create / edit form for quotation, order, invoice and return.</summary>
        public ActionResult DocumentForm(string type, int? id, int? fromOrder, int? fromInvoice, int? customerId)
        {
            ViewBag.DocType = (type ?? "quotation").ToLowerInvariant();
            ViewBag.DocId = id ?? 0;
            ViewBag.FromOrder = fromOrder ?? 0;
            ViewBag.FromInvoice = fromInvoice ?? 0;
            ViewBag.CustomerId = customerId ?? 0;
            return View();
        }

        /// <summary>Read-only / printable document with workflow actions.</summary>
        public ActionResult DocumentView(string type, int id)
        {
            ViewBag.DocType = (type ?? "invoice").ToLowerInvariant();
            ViewBag.DocId = id;
            return View();
        }

        #endregion

        #region Lookups

        [HttpGet]
        public async Task<JsonResult> GetLookups()
        {
            try
            {
                var organizations = await _accountService.GetAllOrganizationAsync();
                var projects = await _accountService.GetAllProjectAsync();
                var accounts = await _accountService.GetAllAccountAsync();
                var customers = await _sales.GetCustomersAsync(null, null, true);
                var products = await _sales.GetProductsAsync(null, true);
                var salespersons = await _sales.GetSalespersonsAsync(true);
                var groups = await _sales.GetCustomerGroupsAsync(true);

                return Ok(new
                {
                    organizations = organizations.Select(o => new { o.OrganizationID, o.Name }),
                    projects = projects.Select(p => new { p.ProjectID, p.OrganizationID, p.Name }),
                    accounts = accounts.Select(a => new { a.AccountID, a.AccountCode, a.AccountName, a.HeadName, a.TypeName }),
                    customers = customers.Select(c => new { c.CustomerID, c.CustomerCode, c.CustomerName, c.PaymentTermDays, c.SalespersonID, c.CreditLimit, c.Balance }),
                    products = products.Select(p => new { p.ProductID, p.ProductCode, p.ProductName, p.ProductType, p.UnitOfMeasure, p.UnitPrice, p.TaxPercent }),
                    salespersons = salespersons.Select(s => new { s.SalespersonID, s.EmployeeName, s.CommissionPercent }),
                    groups = groups.Select(g => new { g.CustomerGroupID, g.GroupName })
                });
            }
            catch (Exception ex) { return Fail(ex, "Sales GetLookups"); }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> GetEmployees()
        {
            try
            {
                var employees = await _hrService.GetAllEmployeesAsync();
                return Ok(employees.Select(e => new { e.EmployeeID, e.EmployeeCode, Name = (e.FirstName + " " + e.LastName).Trim() }));
            }
            catch (Exception ex) { return Fail(ex, "Sales GetEmployees"); }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> GetOpenPayrollPeriods()
        {
            try
            {
                var periods = await _payrollService.GetAllPayrollPeriodsAsync();
                return Ok(periods.Where(p => !p.IsLocked && (p.Status == "Draft" || p.Status == "Generated"))
                                 .Select(p => new { p.PeriodId, p.Name, p.Status }));
            }
            catch (Exception ex) { return Fail(ex, "Sales GetOpenPayrollPeriods"); }
        }

        #endregion

        #region Customer groups

        [HttpGet]
        public async Task<JsonResult> GetCustomerGroups() { try { return Ok(await _sales.GetCustomerGroupsAsync()); } catch (Exception ex) { return Fail(ex, "GetCustomerGroups"); } }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> SaveCustomerGroup(CustomerGroup model)
        {
            try { return Ok(await _sales.SaveCustomerGroupAsync(model, GetCurrentUserId()), "Customer group saved."); }
            catch (Exception ex) { return Fail(ex, "SaveCustomerGroup"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> DeleteCustomerGroup(int id)
        {
            try { var r = await _sales.DeleteCustomerGroupAsync(id); return Json(new { success = r.Success, message = r.Message }); }
            catch (Exception ex) { return Fail(ex, "DeleteCustomerGroup"); }
        }

        #endregion

        #region Customers

        [HttpGet]
        public async Task<JsonResult> GetCustomers(string search = null, int? groupId = null, bool activeOnly = false)
        {
            try { return Ok(await _sales.GetCustomersAsync(search, groupId, activeOnly)); } catch (Exception ex) { return Fail(ex, "GetCustomers"); }
        }

        [HttpGet]
        public async Task<JsonResult> GetCustomer(int id)
        {
            try { return Ok(await _sales.GetCustomerByIdAsync(id)); } catch (Exception ex) { return Fail(ex, "GetCustomer"); }
        }

        [HttpPost]
        public async Task<JsonResult> SaveCustomer(Customer model)
        {
            try { return Ok(await _sales.SaveCustomerAsync(model, GetCurrentUserId()), "Customer saved."); }
            catch (Exception ex) { return Fail(ex, "SaveCustomer"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> DeleteCustomer(int id)
        {
            try { var r = await _sales.DeleteCustomerAsync(id, GetCurrentUserId()); return Json(new { success = r.Success, message = r.Message }); }
            catch (Exception ex) { return Fail(ex, "DeleteCustomer"); }
        }

        #endregion

        #region Products & pricing

        [HttpGet]
        public async Task<JsonResult> GetProducts(string search = null, bool activeOnly = false)
        {
            try { return Ok(await _sales.GetProductsAsync(search, activeOnly)); } catch (Exception ex) { return Fail(ex, "GetProducts"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> SaveProduct(Product model)
        {
            try { return Ok(await _sales.SaveProductAsync(model, GetCurrentUserId()), "Product saved."); }
            catch (Exception ex) { return Fail(ex, "SaveProduct"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> DeleteProduct(int id)
        {
            try { var r = await _sales.DeleteProductAsync(id, GetCurrentUserId()); return Json(new { success = r.Success, message = r.Message }); }
            catch (Exception ex) { return Fail(ex, "DeleteProduct"); }
        }

        [HttpGet]
        public async Task<JsonResult> GetPriceRules(int? productId = null)
        {
            try { return Ok(await _sales.GetSalesPricesAsync(productId)); } catch (Exception ex) { return Fail(ex, "GetPriceRules"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> SavePriceRule(SalesPrice model)
        {
            try { return Ok(await _sales.SaveSalesPriceAsync(model, GetCurrentUserId()), "Price rule saved."); }
            catch (Exception ex) { return Fail(ex, "SavePriceRule"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> DeletePriceRule(int id)
        {
            try { return Ok(await _sales.DeleteSalesPriceAsync(id), "Price rule deleted."); } catch (Exception ex) { return Fail(ex, "DeletePriceRule"); }
        }

        [HttpGet]
        public async Task<JsonResult> GetPrice(int productId, int? customerId = null, decimal quantity = 1, DateTime? date = null)
        {
            try { return Ok(await _sales.GetPriceAsync(productId, customerId, quantity, date)); } catch (Exception ex) { return Fail(ex, "GetPrice"); }
        }

        #endregion

        #region Salespersons

        [HttpGet]
        public async Task<JsonResult> GetSalespersons() { try { return Ok(await _sales.GetSalespersonsAsync()); } catch (Exception ex) { return Fail(ex, "GetSalespersons"); } }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> SaveSalesperson(Salesperson model)
        {
            try { return Ok(await _sales.SaveSalespersonAsync(model, GetCurrentUserId()), "Salesperson saved."); }
            catch (Exception ex) { return Fail(ex, "SaveSalesperson"); }
        }

        #endregion

        #region Documents (quotation / order / invoice / return / delivery)

        [HttpGet]
        public async Task<JsonResult> GetDocuments(string type, int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
        {
            try
            {
                var f = Filter(customerId, status, fromDate, toDate, search);
                switch ((type ?? "").ToLowerInvariant())
                {
                    case "quotation": return Ok(await _sales.GetQuotationsAsync(f));
                    case "order": return Ok(await _sales.GetOrdersAsync(f));
                    case "invoice": return Ok(await _sales.GetInvoicesAsync(f));
                    case "return": return Ok(await _sales.GetReturnsAsync(f));
                    case "delivery": return Ok(await _sales.GetDeliveriesAsync(f));
                    default: throw new ArgumentException("Unknown document type.");
                }
            }
            catch (Exception ex) { return Fail(ex, "GetDocuments " + type); }
        }

        [HttpGet]
        public async Task<JsonResult> GetDocument(string type, int id)
        {
            try
            {
                object doc;
                switch ((type ?? "").ToLowerInvariant())
                {
                    case "quotation": doc = await _sales.GetQuotationByIdAsync(id); break;
                    case "order":
                        var order = await _sales.GetOrderByIdAsync(id);
                        if (order != null)
                            return Ok(new { document = order, deliveries = await _sales.GetDeliveriesAsync(null, id),
                                            invoices = await _sales.GetInvoicesAsync(new SalesDocumentFilter { SalesOrderID = id }) });
                        doc = null; break;
                    case "invoice": doc = await _sales.GetInvoiceByIdAsync(id); break;
                    case "return": doc = await _sales.GetReturnByIdAsync(id); break;
                    case "delivery": doc = await _sales.GetDeliveryByIdAsync(id); break;
                    default: throw new ArgumentException("Unknown document type.");
                }
                if (doc == null) throw new InvalidOperationException("Document not found.");
                return Ok(new { document = doc });
            }
            catch (Exception ex) { return Fail(ex, "GetDocument " + type); }
        }

        [HttpGet]
        public async Task<JsonResult> BuildInvoiceFromOrder(int orderId)
        {
            try { return Ok(await _sales.BuildInvoiceFromOrderAsync(orderId)); } catch (Exception ex) { return Fail(ex, "BuildInvoiceFromOrder"); }
        }

        [HttpGet]
        public async Task<JsonResult> BuildReturnFromInvoice(int invoiceId)
        {
            try { return Ok(await _sales.BuildReturnFromInvoiceAsync(invoiceId)); } catch (Exception ex) { return Fail(ex, "BuildReturnFromInvoice"); }
        }

        [HttpPost]
        public async Task<JsonResult> SaveQuotation(SalesQuotation model)
        {
            try { return Ok(await _sales.SaveQuotationAsync(model, GetCurrentUserId()), "Quotation saved."); } catch (Exception ex) { return Fail(ex, "SaveQuotation"); }
        }

        [HttpPost]
        public async Task<JsonResult> SaveOrder(SalesOrder model)
        {
            try { return Ok(await _sales.SaveOrderAsync(model, GetCurrentUserId()), "Sales order saved."); } catch (Exception ex) { return Fail(ex, "SaveOrder"); }
        }

        [HttpPost]
        public async Task<JsonResult> SaveInvoice(SalesInvoice model)
        {
            try { return Ok(await _sales.SaveInvoiceAsync(model, GetCurrentUserId()), "Invoice saved as draft."); } catch (Exception ex) { return Fail(ex, "SaveInvoice"); }
        }

        [HttpPost]
        public async Task<JsonResult> SaveReturn(SalesReturn model)
        {
            try { return Ok(await _sales.SaveReturnAsync(model, GetCurrentUserId()), "Credit note saved as draft."); } catch (Exception ex) { return Fail(ex, "SaveReturn"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> CreateDelivery(Delivery model)
        {
            try { return Ok(await _sales.CreateDeliveryAsync(model, GetCurrentUserId()), "Delivery created."); } catch (Exception ex) { return Fail(ex, "CreateDelivery"); }
        }

        /// <summary>
        /// Workflow actions. quotation: send / accept / reject / cancel / reopen / convert;
        /// order: confirm / cancel / close / reopen / draft;  invoice: post / cancel / delete;
        /// return: post / cancel / delete;  delivery: cancel.
        /// </summary>
        [HttpPost]
        public async Task<JsonResult> DocumentAction(string type, int id, string action, string reason = null)
        {
            try
            {
                var user = GetCurrentUserId();
                action = (action ?? "").ToLowerInvariant();
                if (!SalesActionRules.IsAllowed(GetCurrentRoleName(), type, action))
                    return Json(new { success = false, message = $"Access denied: the {GetCurrentRoleName()} role is not allowed to {action} this {type}." });
                switch ((type ?? "").ToLowerInvariant())
                {
                    case "quotation":
                        if (action == "convert")
                        {
                            var orderId = await _sales.ConvertQuotationToOrderAsync(id, user);
                            return Ok(new { redirectType = "order", redirectId = orderId }, "Sales order created from quotation.");
                        }
                        await _sales.ChangeQuotationStatusAsync(id, action, user);
                        break;
                    case "order":
                        await _sales.ChangeOrderStatusAsync(id, action, user);
                        break;
                    case "invoice":
                        if (action == "post") { var t = await _sales.PostInvoiceAsync(id, user); return Ok(t, "Invoice posted to the ledger."); }
                        if (action == "cancel") await _sales.CancelInvoiceAsync(id, reason, user);
                        else if (action == "delete") await _sales.DeleteDraftInvoiceAsync(id);
                        else throw new ArgumentException("Unknown action.");
                        break;
                    case "return":
                        if (action == "post") { var t = await _sales.PostReturnAsync(id, user); return Ok(t, "Credit note posted."); }
                        if (action == "cancel") await _sales.CancelReturnAsync(id, reason, user);
                        else if (action == "delete") await _sales.DeleteDraftReturnAsync(id);
                        else throw new ArgumentException("Unknown action.");
                        break;
                    case "delivery":
                        if (action != "cancel") throw new ArgumentException("Unknown action.");
                        await _sales.CancelDeliveryAsync(id, user);
                        break;
                    default:
                        throw new ArgumentException("Unknown document type.");
                }
                return Ok(null, "Done.");
            }
            catch (Exception ex) { return Fail(ex, $"DocumentAction {type} {action} {id}"); }
        }

        #endregion

        #region Payments & allocations

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetPayments(int? customerId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null, string search = null)
        {
            try { return Ok(await _sales.GetPaymentsAsync(Filter(customerId, status, fromDate, toDate, search))); } catch (Exception ex) { return Fail(ex, "GetPayments"); }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetPayment(int id)
        {
            try { return Ok(await _sales.GetPaymentByIdAsync(id)); } catch (Exception ex) { return Fail(ex, "GetPayment"); }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetOutstandingInvoices(int? customerId = null)
        {
            try { return Ok(await _sales.GetOutstandingInvoicesAsync(customerId)); } catch (Exception ex) { return Fail(ex, "GetOutstandingInvoices"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> ReceivePayment(CustomerPayment model)
        {
            try { return Ok(await _sales.ReceivePaymentAsync(model, GetCurrentUserId()), "Payment received and posted."); } catch (Exception ex) { return Fail(ex, "ReceivePayment"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> AllocatePayment(int paymentId, List<PaymentAllocation> allocations)
        {
            try { return Ok(await _sales.AllocatePaymentAsync(paymentId, allocations, GetCurrentUserId()), "Payment allocated."); } catch (Exception ex) { return Fail(ex, "AllocatePayment"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> AllocateCreditNote(int returnId, List<PaymentAllocation> allocations)
        {
            try { return Ok(await _sales.AllocateCreditNoteAsync(returnId, allocations, GetCurrentUserId()), "Credit note applied."); } catch (Exception ex) { return Fail(ex, "AllocateCreditNote"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> CancelPayment(int id, string reason)
        {
            try { return Ok(await _sales.CancelPaymentAsync(id, reason, GetCurrentUserId()), "Payment cancelled and reversed."); } catch (Exception ex) { return Fail(ex, "CancelPayment"); }
        }

        #endregion

        #region Commissions

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetCommissions(int? salespersonId = null, string status = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            try { return Ok(await _sales.GetCommissionsAsync(salespersonId, status, fromDate, toDate)); } catch (Exception ex) { return Fail(ex, "GetCommissions"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> ApproveCommissions(List<int> ids)
        {
            try { var n = await _sales.ApproveCommissionsAsync(ids, GetCurrentUserId()); return Ok(n, $"{n} commission(s) approved."); } catch (Exception ex) { return Fail(ex, "ApproveCommissions"); }
        }

        [HttpPost]
        [CustomAuthorize(ErpRoles.SalesManage)]
        public async Task<JsonResult> TransferCommissions(List<int> ids, int periodId)
        {
            try { var n = await _sales.TransferCommissionsToPayrollAsync(ids, periodId, GetCurrentUserId()); return Ok(n, $"{n} commission(s) added to payroll as bonus."); }
            catch (Exception ex) { return Fail(ex, "TransferCommissions"); }
        }

        #endregion

        #region Reports

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetDashboard() { try { return Ok(await _sales.GetDashboardAsync()); } catch (Exception ex) { return Fail(ex, "Sales GetDashboard"); } }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetStatement(int customerId, DateTime fromDate, DateTime toDate)
        {
            try { return Ok(await _sales.GetCustomerStatementAsync(customerId, fromDate, toDate)); } catch (Exception ex) { return Fail(ex, "GetStatement"); }
        }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetAging() { try { return Ok(await _sales.GetCustomerAgingAsync()); } catch (Exception ex) { return Fail(ex, "GetAging"); } }

        [HttpGet]
        [CustomAuthorize(ErpRoles.SalesFinance)]
        public async Task<JsonResult> GetSalesSummary(DateTime fromDate, DateTime toDate, string groupBy = "customer")
        {
            try { return Ok(await _sales.GetSalesSummaryAsync(fromDate, toDate, groupBy)); } catch (Exception ex) { return Fail(ex, "GetSalesSummary"); }
        }

        #endregion
    }
}
