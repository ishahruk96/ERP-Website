using Dapper;
using ERP.Common.Models.Sales;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    /// <summary>Customer statement, aging, sales analysis and dashboard.</summary>
    public partial class SalesRepository
    {
        public async Task<CustomerStatement> GetCustomerStatementAsync(int customerId, DateTime fromDate, DateTime toDate)
        {
            using (var con = CreateConnection())
            {
                var statement = new CustomerStatement { FromDate = fromDate.Date, ToDate = toDate.Date };

                statement.OpeningBalance = await con.ExecuteScalarAsync<decimal>(@"
                    SELECT ISNULL(SUM(Debit - Credit), 0) FROM sales.vw_CustomerLedger
                    WHERE CustomerID = @customerId AND EntryDate < @fromDate", new { customerId, fromDate = fromDate.Date });

                statement.Entries = (await con.QueryAsync<CustomerLedgerEntry>(@"
                    SELECT CustomerID, EntryDate, EntryType, DocumentID, DocumentNumber, Description, Debit, Credit
                    FROM sales.vw_CustomerLedger
                    WHERE CustomerID = @customerId AND EntryDate BETWEEN @fromDate AND @toDate
                    ORDER BY EntryDate, SortOrder, DocumentID",
                    new { customerId, fromDate = fromDate.Date, toDate = toDate.Date })).ToList();

                var running = statement.OpeningBalance;
                foreach (var e in statement.Entries)
                {
                    running += e.Debit - e.Credit;
                    e.RunningBalance = running;
                }

                statement.TotalDebit = statement.Entries.Sum(e => e.Debit);
                statement.TotalCredit = statement.Entries.Sum(e => e.Credit);
                statement.ClosingBalance = running;
                return statement;
            }
        }

        /// <summary>
        /// Aging per customer from open invoices (by due date). Unapplied credits (unallocated receipts and
        /// credit notes) and opening balances are shown separately so TotalDue is the net amount owed.
        /// </summary>
        public async Task<IEnumerable<CustomerAgingRow>> GetCustomerAgingAsync()
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<CustomerAgingRow>(@"
                    ;WITH inv AS (
                        SELECT CustomerID,
                               SUM(CASE WHEN AgingBucket = 'Current' THEN BalanceDue ELSE 0 END) AS [Current],
                               SUM(CASE WHEN AgingBucket = '1-30'    THEN BalanceDue ELSE 0 END) AS Days1To30,
                               SUM(CASE WHEN AgingBucket = '31-60'   THEN BalanceDue ELSE 0 END) AS Days31To60,
                               SUM(CASE WHEN AgingBucket = '61-90'   THEN BalanceDue ELSE 0 END) AS Days61To90,
                               SUM(CASE WHEN AgingBucket = '90+'     THEN BalanceDue ELSE 0 END) AS Over90
                        FROM sales.vw_InvoiceOutstanding GROUP BY CustomerID
                    ),
                    credits AS (
                        SELECT CustomerID, SUM(Amt) AS UnappliedCredits FROM (
                            SELECT CustomerID, UnallocatedAmount AS Amt FROM sales.CustomerPayments WHERE Status = 'Posted' AND UnallocatedAmount > 0
                            UNION ALL
                            SELECT CustomerID, TotalAmount - AllocatedAmount FROM sales.SalesReturns WHERE Status = 'Posted' AND TotalAmount > AllocatedAmount AND IsDeleted = 0
                        ) x GROUP BY CustomerID
                    )
                    SELECT c.CustomerID, c.CustomerCode, c.CustomerName,
                           ISNULL(i.[Current], 0) + CASE WHEN c.OpeningBalance > 0 THEN c.OpeningBalance ELSE 0 END AS [Current],
                           ISNULL(i.Days1To30, 0) AS Days1To30, ISNULL(i.Days31To60, 0) AS Days31To60,
                           ISNULL(i.Days61To90, 0) AS Days61To90, ISNULL(i.Over90, 0) AS Over90,
                           ISNULL(cr.UnappliedCredits, 0) + CASE WHEN c.OpeningBalance < 0 THEN -c.OpeningBalance ELSE 0 END AS UnappliedCredits,
                           ISNULL(i.[Current], 0) + ISNULL(i.Days1To30, 0) + ISNULL(i.Days31To60, 0) + ISNULL(i.Days61To90, 0) + ISNULL(i.Over90, 0)
                             + c.OpeningBalance - ISNULL(cr.UnappliedCredits, 0) AS TotalDue
                    FROM sales.Customers c
                    LEFT JOIN inv i ON i.CustomerID = c.CustomerID
                    LEFT JOIN credits cr ON cr.CustomerID = c.CustomerID
                    WHERE c.IsDeleted = 0 AND (i.CustomerID IS NOT NULL OR cr.CustomerID IS NOT NULL OR c.OpeningBalance <> 0)
                    ORDER BY TotalDue DESC");
        }

        /// <summary>Net sales (posted invoices less posted credit notes) grouped by customer, product, salesperson or month.</summary>
        public async Task<IEnumerable<SalesSummaryRow>> GetSalesSummaryAsync(DateTime fromDate, DateTime toDate, string groupBy)
        {
            string keySql, nameSql;
            switch ((groupBy ?? "customer").ToLowerInvariant())
            {
                case "product":
                    keySql = "CAST(x.ProductID AS NVARCHAR(20))"; nameSql = "MAX(p.ProductCode + ' - ' + p.ProductName)"; break;
                case "salesperson":
                    keySql = "CAST(ISNULL(x.SalespersonID, 0) AS NVARCHAR(20))"; nameSql = "MAX(ISNULL(e.FirstName + ' ' + ISNULL(e.LastName, ''), '(No salesperson)'))"; break;
                case "month":
                    keySql = "CONVERT(NVARCHAR(7), x.DocDate, 126)"; nameSql = "MAX(CONVERT(NVARCHAR(7), x.DocDate, 126))"; break;
                default:
                    keySql = "CAST(x.CustomerID AS NVARCHAR(20))"; nameSql = "MAX(c.CustomerCode + ' - ' + c.CustomerName)"; break;
            }

            var sql = $@"
                ;WITH x AS (
                    SELECT i.InvoiceID AS DocID, 'INV' AS DocType, i.InvoiceDate AS DocDate, i.CustomerID, i.SalespersonID, d.ProductID,
                           d.Quantity AS Qty, d.Quantity * d.UnitPrice - d.DiscountAmount AS Net, d.TaxAmount AS Tax, CAST(0 AS DECIMAL(18,2)) AS Ret
                    FROM sales.SalesInvoices i INNER JOIN sales.SalesInvoiceDetails d ON d.InvoiceID = i.InvoiceID
                    WHERE i.Status IN ('Posted','PartiallyPaid','Paid') AND i.IsDeleted = 0 AND i.InvoiceDate BETWEEN @fromDate AND @toDate
                    UNION ALL
                    SELECT r.SalesReturnID, 'CN', r.ReturnDate, r.CustomerID, i.SalespersonID, d.ProductID,
                           -d.Quantity, -(d.Quantity * d.UnitPrice - d.DiscountAmount), -d.TaxAmount, d.Quantity * d.UnitPrice - d.DiscountAmount
                    FROM sales.SalesReturns r INNER JOIN sales.SalesReturnDetails d ON d.SalesReturnID = r.SalesReturnID
                    LEFT JOIN sales.SalesInvoices i ON i.InvoiceID = r.InvoiceID
                    WHERE r.Status = 'Posted' AND r.IsDeleted = 0 AND r.ReturnDate BETWEEN @fromDate AND @toDate
                )
                SELECT {keySql} AS GroupKey, {nameSql} AS GroupName,
                       COUNT(DISTINCT CASE WHEN x.DocType = 'INV' THEN x.DocID END) AS DocumentCount,
                       SUM(x.Qty) AS Quantity, SUM(x.Net) AS NetSales, SUM(x.Tax) AS TaxAmount, SUM(x.Net + x.Tax) AS TotalAmount, SUM(x.Ret) AS Returns
                FROM x
                LEFT JOIN sales.Customers c ON c.CustomerID = x.CustomerID
                LEFT JOIN sales.Products p ON p.ProductID = x.ProductID
                LEFT JOIN sales.Salespersons sp ON sp.SalespersonID = x.SalespersonID
                LEFT JOIN hr.Employees e ON e.EmployeeID = sp.EmployeeID
                GROUP BY {keySql}
                ORDER BY {((groupBy ?? "").ToLowerInvariant() == "month" ? "GroupKey" : "NetSales DESC")}";

            using (var con = CreateConnection())
                return await con.QueryAsync<SalesSummaryRow>(sql, new { fromDate = fromDate.Date, toDate = toDate.Date });
        }

        public async Task<SalesDashboard> GetDashboardAsync()
        {
            using (var con = CreateConnection())
            {
                var d = await con.QueryFirstAsync<SalesDashboard>(@"
                    DECLARE @m DATE = DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1);
                    DECLARE @lm DATE = DATEADD(MONTH, -1, @m);
                    SELECT
                      ISNULL((SELECT SUM(TotalAmount - TaxAmount - ShippingCharge) FROM sales.SalesInvoices WHERE Status IN ('Posted','PartiallyPaid','Paid') AND InvoiceDate >= @m), 0) AS SalesThisMonth,
                      ISNULL((SELECT SUM(TotalAmount - TaxAmount - ShippingCharge) FROM sales.SalesInvoices WHERE Status IN ('Posted','PartiallyPaid','Paid') AND InvoiceDate >= @lm AND InvoiceDate < @m), 0) AS SalesLastMonth,
                      ISNULL((SELECT SUM(Amount) FROM sales.CustomerPayments WHERE Status = 'Posted' AND PaymentDate >= @m), 0) AS ReceiptsThisMonth,
                      ISNULL((SELECT SUM(Balance) FROM sales.vw_CustomerBalances), 0) AS TotalReceivable,
                      ISNULL((SELECT SUM(BalanceDue) FROM sales.vw_InvoiceOutstanding WHERE DaysOverdue > 0), 0) AS OverdueReceivable,
                      (SELECT COUNT(*) FROM sales.SalesQuotations WHERE Status IN ('Draft','Sent','Accepted') AND IsDeleted = 0) AS OpenQuotations,
                      (SELECT COUNT(*) FROM sales.SalesOrders WHERE Status = 'Confirmed' AND IsDeleted = 0) AS OpenOrders,
                      (SELECT COUNT(*) FROM sales.SalesInvoices WHERE Status = 'Draft' AND IsDeleted = 0) AS DraftInvoices,
                      (SELECT COUNT(*) FROM sales.vw_InvoiceOutstanding WHERE DaysOverdue > 0) AS OverdueInvoices;");

                var today = DateTime.Today;
                d.TopCustomers = (await GetSalesSummaryAsync(new DateTime(today.Year, 1, 1), today, "customer")).Take(5).ToList();
                d.MonthlySales = (await GetSalesSummaryAsync(new DateTime(today.Year, today.Month, 1).AddMonths(-11), today, "month")).ToList();
                return d;
            }
        }
    }
}
