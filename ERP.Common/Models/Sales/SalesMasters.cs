using System;
using System.Collections.Generic;

namespace ERP.Common.Models.Sales
{
    public class CustomerGroup
    {
        public int CustomerGroupID { get; set; }
        public string GroupName { get; set; }
        public string Description { get; set; }
        public decimal DefaultDiscountPercent { get; set; }
        public int DefaultPaymentTermDays { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        public int CustomerCount { get; set; }
    }

    public class Customer
    {
        public int CustomerID { get; set; }
        public string CustomerCode { get; set; }
        public string CustomerName { get; set; }
        public int? CustomerGroupID { get; set; }
        public string ContactPerson { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Mobile { get; set; }
        public string TaxNumber { get; set; }
        public decimal CreditLimit { get; set; }
        public int PaymentTermDays { get; set; }
        public decimal OpeningBalance { get; set; }
        public DateTime? OpeningBalanceDate { get; set; }
        public int? ReceivableAccountID { get; set; }
        public int? SalespersonID { get; set; }
        public int? OrganizationID { get; set; }
        public string Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        // display
        public string GroupName { get; set; }
        public string SalespersonName { get; set; }
        public string ReceivableAccountName { get; set; }
        public decimal Balance { get; set; }
        public decimal GroupDiscountPercent { get; set; }

        public List<CustomerAddress> Addresses { get; set; } = new List<CustomerAddress>();
    }

    public class CustomerAddress
    {
        public int AddressID { get; set; }
        public int CustomerID { get; set; }
        public string AddressType { get; set; } = "Billing";   // Billing | Shipping
        public string AddressLine1 { get; set; }
        public string AddressLine2 { get; set; }
        public string City { get; set; }
        public string State { get; set; }
        public string PostalCode { get; set; }
        public string Country { get; set; }
        public bool IsDefault { get; set; }

        public string FullAddress
        {
            get
            {
                var parts = new List<string>();
                foreach (var p in new[] { AddressLine1, AddressLine2, City, State, PostalCode, Country })
                    if (!string.IsNullOrWhiteSpace(p)) parts.Add(p.Trim());
                return string.Join(", ", parts);
            }
        }
    }

    public class Product
    {
        public int ProductID { get; set; }
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string Description { get; set; }
        public string ProductType { get; set; } = "Goods";     // Goods | Service
        public string UnitOfMeasure { get; set; } = "Pcs";
        public decimal UnitPrice { get; set; }
        public decimal TaxPercent { get; set; }
        public int? RevenueAccountID { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        public string RevenueAccountName { get; set; }
    }

    /// <summary>
    /// Price / discount rule. Scope: a specific customer, a customer group, or everybody (both null).
    /// UnitPrice NULL = keep the product price and only apply DiscountPercent.
    /// </summary>
    public class SalesPrice
    {
        public int SalesPriceID { get; set; }
        public int ProductID { get; set; }
        public int? CustomerGroupID { get; set; }
        public int? CustomerID { get; set; }
        public decimal MinQuantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }

        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string GroupName { get; set; }
        public string CustomerName { get; set; }
    }

    /// <summary>Result of price resolution for one product / customer / quantity / date.</summary>
    public class PriceQuote
    {
        public int ProductID { get; set; }
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string UnitOfMeasure { get; set; }
        public decimal ListPrice { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public string Source { get; set; }       // List price | Customer price | Group price | General price | Group discount
    }

    public class Salesperson
    {
        public int SalespersonID { get; set; }
        public int EmployeeID { get; set; }
        public decimal CommissionPercent { get; set; }
        public decimal MonthlyTarget { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public Guid? UpdatedBy { get; set; }

        // from hr.Employees
        public string EmployeeCode { get; set; }
        public string EmployeeName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public decimal CurrentMonthSales { get; set; }
    }
}
