/* =====================================================================================
   STEP 2 - SCRIPT 03 : Sales module (schema [sales])
   -------------------------------------------------------------------------------------
   Run AFTER scripts 01 and 02 (it uses Account.AccountMappings / TransactionAdjustments),
   with your ERP database selected.  Idempotent: tables are only created when missing,
   views are CREATE OR ALTER.

   Tables
     sales.DocumentSequences     document numbering (QT-, SO-, DN-, INV-, RCPT-, CN-, CUS-, PRD-)
     sales.CustomerGroups        default discount % and payment terms per group
     sales.Customers             credit limit, payment terms, optional own receivable account
     sales.CustomerAddresses     billing / shipping addresses
     sales.Products              minimal product / service catalogue (shared with a future Inventory module)
     sales.SalesPrices           price & discount rules (replaces separate SalesPrices / SalesDiscounts)
     sales.Salespersons          links an hr.Employees row to sales (commission %, target)
     sales.SalesQuotations / SalesQuotationDetails
     sales.SalesOrders     / SalesOrderDetails        (delivered / invoiced quantity per line)
     sales.Deliveries      / DeliveryDetails
     sales.SalesInvoices   / SalesInvoiceDetails      (posted to Account.Transactions)
     sales.CustomerPayments                           (posted to Account.Transactions)
     sales.SalesReturns    / SalesReturnDetails       (= credit notes, posted to Account.Transactions)
     sales.PaymentAllocations                         (payment or credit note -> invoice)
     sales.SalesCommissions                           (-> payroll.BonusEntries)
   Views
     sales.vw_CustomerLedger      customer statement lines (replaces a stored CustomerLedger table)
     sales.vw_CustomerBalances    balance per customer
     sales.vw_InvoiceOutstanding  open invoices with aging bucket
   ===================================================================================== */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF SCHEMA_ID(N'sales') IS NULL
    EXEC(N'CREATE SCHEMA [sales]');
GO

/* ---------------------------------------------------------------- Document numbering */
IF OBJECT_ID(N'sales.DocumentSequences', N'U') IS NULL
CREATE TABLE sales.DocumentSequences(
    DocumentType  NVARCHAR(30) NOT NULL CONSTRAINT PK_SalesDocumentSequences PRIMARY KEY,
    Prefix        NVARCHAR(10) NOT NULL,
    NextNumber    INT          NOT NULL CONSTRAINT DF_SalesDocumentSequences_Next DEFAULT (1),
    PadLength     TINYINT      NOT NULL CONSTRAINT DF_SalesDocumentSequences_Pad DEFAULT (6)
);
GO
;WITH s(DocumentType, Prefix, PadLength) AS (
    SELECT 'Customer','CUS-',5 UNION ALL SELECT 'Product','PRD-',5 UNION ALL
    SELECT 'Quotation','QT-',6 UNION ALL SELECT 'SalesOrder','SO-',6 UNION ALL
    SELECT 'Delivery','DN-',6 UNION ALL SELECT 'Invoice','INV-',6 UNION ALL
    SELECT 'Payment','RCPT-',6 UNION ALL SELECT 'SalesReturn','CN-',6
)
INSERT INTO sales.DocumentSequences(DocumentType, Prefix, PadLength)
SELECT DocumentType, Prefix, PadLength FROM s
WHERE NOT EXISTS (SELECT 1 FROM sales.DocumentSequences d WHERE d.DocumentType = s.DocumentType);
GO

/* ---------------------------------------------------------------- Customer groups */
IF OBJECT_ID(N'sales.CustomerGroups', N'U') IS NULL
CREATE TABLE sales.CustomerGroups(
    CustomerGroupID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerGroups PRIMARY KEY,
    GroupName              NVARCHAR(100) NOT NULL CONSTRAINT UQ_CustomerGroups_Name UNIQUE,
    Description            NVARCHAR(250) NULL,
    DefaultDiscountPercent DECIMAL(5,2)  NOT NULL CONSTRAINT DF_CustomerGroups_Disc DEFAULT (0),
    DefaultPaymentTermDays INT           NOT NULL CONSTRAINT DF_CustomerGroups_Terms DEFAULT (0),
    IsActive               BIT           NOT NULL CONSTRAINT DF_CustomerGroups_IsActive DEFAULT (1),
    CreatedDate            DATETIME      NOT NULL CONSTRAINT DF_CustomerGroups_Created DEFAULT (GETDATE()),
    CreatedBy              UNIQUEIDENTIFIER NULL,
    UpdatedDate            DATETIME NULL,
    UpdatedBy              UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_CustomerGroups_Disc CHECK (DefaultDiscountPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Salespersons */
IF OBJECT_ID(N'sales.Salespersons', N'U') IS NULL
CREATE TABLE sales.Salespersons(
    SalespersonID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Salespersons PRIMARY KEY,
    EmployeeID        INT NOT NULL CONSTRAINT UQ_Salespersons_Employee UNIQUE
                          CONSTRAINT FK_Salespersons_Employees REFERENCES hr.Employees(EmployeeID),
    CommissionPercent DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Salespersons_Comm DEFAULT (0),
    MonthlyTarget     DECIMAL(18,2) NOT NULL CONSTRAINT DF_Salespersons_Target DEFAULT (0),
    IsActive          BIT NOT NULL CONSTRAINT DF_Salespersons_IsActive DEFAULT (1),
    CreatedDate       DATETIME NOT NULL CONSTRAINT DF_Salespersons_Created DEFAULT (GETDATE()),
    CreatedBy         UNIQUEIDENTIFIER NULL,
    UpdatedDate       DATETIME NULL,
    UpdatedBy         UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_Salespersons_Comm CHECK (CommissionPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Customers */
IF OBJECT_ID(N'sales.Customers', N'U') IS NULL
CREATE TABLE sales.Customers(
    CustomerID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    CustomerCode        NVARCHAR(30)  NOT NULL CONSTRAINT UQ_Customers_Code UNIQUE,
    CustomerName        NVARCHAR(200) NOT NULL,
    CustomerGroupID     INT NULL CONSTRAINT FK_Customers_Groups REFERENCES sales.CustomerGroups(CustomerGroupID),
    ContactPerson       NVARCHAR(150) NULL,
    Email               NVARCHAR(150) NULL,
    Phone               NVARCHAR(50)  NULL,
    Mobile              NVARCHAR(50)  NULL,
    TaxNumber           NVARCHAR(50)  NULL,
    CreditLimit         DECIMAL(18,2) NOT NULL CONSTRAINT DF_Customers_Credit DEFAULT (0),   -- 0 = no limit
    PaymentTermDays     INT           NOT NULL CONSTRAINT DF_Customers_Terms DEFAULT (0),
    OpeningBalance      DECIMAL(18,2) NOT NULL CONSTRAINT DF_Customers_Opening DEFAULT (0),
    OpeningBalanceDate  DATE NULL,
    ReceivableAccountID INT NULL CONSTRAINT FK_Customers_ReceivableAccount REFERENCES Account.Accounts(AccountID),
    SalespersonID       INT NULL CONSTRAINT FK_Customers_Salesperson REFERENCES sales.Salespersons(SalespersonID),
    OrganizationID      INT NULL CONSTRAINT FK_Customers_Organization REFERENCES Account.Organizations(OrganizationID),
    Notes               NVARCHAR(500) NULL,
    IsActive            BIT NOT NULL CONSTRAINT DF_Customers_IsActive DEFAULT (1),
    IsDeleted           BIT NOT NULL CONSTRAINT DF_Customers_IsDeleted DEFAULT (0),
    CreatedDate         DATETIME NOT NULL CONSTRAINT DF_Customers_Created DEFAULT (GETDATE()),
    CreatedBy           UNIQUEIDENTIFIER NULL,
    UpdatedDate         DATETIME NULL,
    UpdatedBy           UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_Customers_Credit CHECK (CreditLimit >= 0),
    CONSTRAINT CK_Customers_Terms CHECK (PaymentTermDays >= 0)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Customers_Name')
    CREATE INDEX IX_Customers_Name ON sales.Customers(CustomerName) WHERE IsDeleted = 0;
GO

IF OBJECT_ID(N'sales.CustomerAddresses', N'U') IS NULL
CREATE TABLE sales.CustomerAddresses(
    AddressID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerAddresses PRIMARY KEY,
    CustomerID   INT NOT NULL CONSTRAINT FK_CustomerAddresses_Customers REFERENCES sales.Customers(CustomerID) ON DELETE CASCADE,
    AddressType  NVARCHAR(20)  NOT NULL CONSTRAINT DF_CustomerAddresses_Type DEFAULT ('Billing'),
    AddressLine1 NVARCHAR(200) NOT NULL,
    AddressLine2 NVARCHAR(200) NULL,
    City         NVARCHAR(100) NULL,
    State        NVARCHAR(100) NULL,
    PostalCode   NVARCHAR(20)  NULL,
    Country      NVARCHAR(100) NULL,
    IsDefault    BIT NOT NULL CONSTRAINT DF_CustomerAddresses_Default DEFAULT (0),
    CONSTRAINT CK_CustomerAddresses_Type CHECK (AddressType IN ('Billing','Shipping'))
);
GO

/* ---------------------------------------------------------------- Products */
IF OBJECT_ID(N'sales.Products', N'U') IS NULL
CREATE TABLE sales.Products(
    ProductID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    ProductCode      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_Products_Code UNIQUE,
    ProductName      NVARCHAR(200) NOT NULL,
    Description      NVARCHAR(500) NULL,
    ProductType      NVARCHAR(20)  NOT NULL CONSTRAINT DF_Products_Type DEFAULT ('Goods'),
    UnitOfMeasure    NVARCHAR(20)  NOT NULL CONSTRAINT DF_Products_UOM DEFAULT ('Pcs'),
    UnitPrice        DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_Price DEFAULT (0),
    TaxPercent       DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Products_Tax DEFAULT (0),
    RevenueAccountID INT NULL CONSTRAINT FK_Products_RevenueAccount REFERENCES Account.Accounts(AccountID),
    IsActive         BIT NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
    IsDeleted        BIT NOT NULL CONSTRAINT DF_Products_IsDeleted DEFAULT (0),
    CreatedDate      DATETIME NOT NULL CONSTRAINT DF_Products_Created DEFAULT (GETDATE()),
    CreatedBy        UNIQUEIDENTIFIER NULL,
    UpdatedDate      DATETIME NULL,
    UpdatedBy        UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_Products_Type CHECK (ProductType IN ('Goods','Service')),
    CONSTRAINT CK_Products_Values CHECK (UnitPrice >= 0 AND TaxPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Price & discount rules */
IF OBJECT_ID(N'sales.SalesPrices', N'U') IS NULL
CREATE TABLE sales.SalesPrices(
    SalesPriceID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesPrices PRIMARY KEY,
    ProductID       INT NOT NULL CONSTRAINT FK_SalesPrices_Products REFERENCES sales.Products(ProductID),
    CustomerGroupID INT NULL CONSTRAINT FK_SalesPrices_Groups REFERENCES sales.CustomerGroups(CustomerGroupID),
    CustomerID      INT NULL CONSTRAINT FK_SalesPrices_Customers REFERENCES sales.Customers(CustomerID),
    MinQuantity     DECIMAL(18,3) NOT NULL CONSTRAINT DF_SalesPrices_MinQty DEFAULT (0),
    UnitPrice       DECIMAL(18,2) NULL,            -- NULL = keep product price, apply discount only
    DiscountPercent DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SalesPrices_Disc DEFAULT (0),
    EffectiveFrom   DATE NOT NULL,
    EffectiveTo     DATE NULL,
    IsActive        BIT NOT NULL CONSTRAINT DF_SalesPrices_IsActive DEFAULT (1),
    CreatedDate     DATETIME NOT NULL CONSTRAINT DF_SalesPrices_Created DEFAULT (GETDATE()),
    CreatedBy       UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_SalesPrices_Target CHECK (NOT (CustomerGroupID IS NOT NULL AND CustomerID IS NOT NULL)),
    CONSTRAINT CK_SalesPrices_Values CHECK ((UnitPrice IS NULL OR UnitPrice >= 0) AND DiscountPercent BETWEEN 0 AND 100 AND MinQuantity >= 0),
    CONSTRAINT CK_SalesPrices_Dates CHECK (EffectiveTo IS NULL OR EffectiveTo >= EffectiveFrom)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesPrices_Product')
    CREATE INDEX IX_SalesPrices_Product ON sales.SalesPrices(ProductID, EffectiveFrom) INCLUDE (CustomerGroupID, CustomerID, MinQuantity, EffectiveTo, IsActive);
GO

/* ---------------------------------------------------------------- Quotations */
IF OBJECT_ID(N'sales.SalesQuotations', N'U') IS NULL
CREATE TABLE sales.SalesQuotations(
    QuotationID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesQuotations PRIMARY KEY,
    QuotationNumber      NVARCHAR(30) NOT NULL CONSTRAINT UQ_SalesQuotations_Number UNIQUE,
    QuotationDate        DATE NOT NULL,
    ValidUntil           DATE NULL,
    CustomerID           INT NOT NULL CONSTRAINT FK_SalesQuotations_Customers REFERENCES sales.Customers(CustomerID),
    SalespersonID        INT NULL CONSTRAINT FK_SalesQuotations_Salesperson REFERENCES sales.Salespersons(SalespersonID),
    OrganizationID       INT NOT NULL CONSTRAINT FK_SalesQuotations_Org REFERENCES Account.Organizations(OrganizationID),
    ProjectID            INT NOT NULL CONSTRAINT FK_SalesQuotations_Project REFERENCES Account.Projects(ProjectID),
    Status               NVARCHAR(20) NOT NULL CONSTRAINT DF_SalesQuotations_Status DEFAULT ('Draft'),  -- Draft, Sent, Accepted, Rejected, Converted, Cancelled
    SubTotal             DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_Sub DEFAULT (0),
    LineDiscountAmount   DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_LD DEFAULT (0),
    HeaderDiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_HD DEFAULT (0),
    TaxAmount            DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_Tax DEFAULT (0),
    ShippingCharge       DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_Ship DEFAULT (0),
    TotalAmount          DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesQuotations_Total DEFAULT (0),
    ConvertedOrderID     INT NULL,
    Notes                NVARCHAR(1000) NULL,
    Terms                NVARCHAR(1000) NULL,
    IsDeleted            BIT NOT NULL CONSTRAINT DF_SalesQuotations_Del DEFAULT (0),
    CreatedDate          DATETIME NOT NULL CONSTRAINT DF_SalesQuotations_Created DEFAULT (GETDATE()),
    CreatedBy            UNIQUEIDENTIFIER NULL,
    UpdatedDate          DATETIME NULL,
    UpdatedBy            UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_SalesQuotations_Status CHECK (Status IN ('Draft','Sent','Accepted','Rejected','Converted','Cancelled'))
);
GO
IF OBJECT_ID(N'sales.SalesQuotationDetails', N'U') IS NULL
CREATE TABLE sales.SalesQuotationDetails(
    QuotationDetailID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesQuotationDetails PRIMARY KEY,
    QuotationID       INT NOT NULL CONSTRAINT FK_SalesQuotationDetails_Header REFERENCES sales.SalesQuotations(QuotationID) ON DELETE CASCADE,
    LineNumber        INT NOT NULL,
    ProductID         INT NOT NULL CONSTRAINT FK_SalesQuotationDetails_Product REFERENCES sales.Products(ProductID),
    Description       NVARCHAR(300) NULL,
    Quantity          DECIMAL(18,3) NOT NULL,
    UnitPrice         DECIMAL(18,2) NOT NULL,
    DiscountPercent   DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SQD_Disc DEFAULT (0),
    DiscountAmount    DECIMAL(18,2) NOT NULL CONSTRAINT DF_SQD_DiscAmt DEFAULT (0),
    TaxPercent        DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SQD_Tax DEFAULT (0),
    TaxAmount         DECIMAL(18,2) NOT NULL CONSTRAINT DF_SQD_TaxAmt DEFAULT (0),
    LineTotal         DECIMAL(18,2) NOT NULL,
    CONSTRAINT CK_SQD_Values CHECK (Quantity > 0 AND UnitPrice >= 0 AND DiscountPercent BETWEEN 0 AND 100 AND TaxPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Sales orders */
IF OBJECT_ID(N'sales.SalesOrders', N'U') IS NULL
CREATE TABLE sales.SalesOrders(
    SalesOrderID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesOrders PRIMARY KEY,
    OrderNumber          NVARCHAR(30) NOT NULL CONSTRAINT UQ_SalesOrders_Number UNIQUE,
    OrderDate            DATE NOT NULL,
    ExpectedDeliveryDate DATE NULL,
    CustomerID           INT NOT NULL CONSTRAINT FK_SalesOrders_Customers REFERENCES sales.Customers(CustomerID),
    QuotationID          INT NULL CONSTRAINT FK_SalesOrders_Quotation REFERENCES sales.SalesQuotations(QuotationID),
    SalespersonID        INT NULL CONSTRAINT FK_SalesOrders_Salesperson REFERENCES sales.Salespersons(SalespersonID),
    OrganizationID       INT NOT NULL CONSTRAINT FK_SalesOrders_Org REFERENCES Account.Organizations(OrganizationID),
    ProjectID            INT NOT NULL CONSTRAINT FK_SalesOrders_Project REFERENCES Account.Projects(ProjectID),
    CustomerPONumber     NVARCHAR(50) NULL,
    ShippingAddressID    INT NULL CONSTRAINT FK_SalesOrders_ShipAddress REFERENCES sales.CustomerAddresses(AddressID),
    Status               NVARCHAR(20) NOT NULL CONSTRAINT DF_SalesOrders_Status DEFAULT ('Draft'),  -- Draft, Confirmed, Closed, Cancelled
    SubTotal             DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_Sub DEFAULT (0),
    LineDiscountAmount   DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_LD DEFAULT (0),
    HeaderDiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_HD DEFAULT (0),
    TaxAmount            DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_Tax DEFAULT (0),
    ShippingCharge       DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_Ship DEFAULT (0),
    TotalAmount          DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesOrders_Total DEFAULT (0),
    Notes                NVARCHAR(1000) NULL,
    IsDeleted            BIT NOT NULL CONSTRAINT DF_SalesOrders_Del DEFAULT (0),
    ConfirmedDate        DATETIME NULL,
    ConfirmedBy          UNIQUEIDENTIFIER NULL,
    CreatedDate          DATETIME NOT NULL CONSTRAINT DF_SalesOrders_Created DEFAULT (GETDATE()),
    CreatedBy            UNIQUEIDENTIFIER NULL,
    UpdatedDate          DATETIME NULL,
    UpdatedBy            UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_SalesOrders_Status CHECK (Status IN ('Draft','Confirmed','Closed','Cancelled'))
);
GO
IF OBJECT_ID(N'sales.SalesOrderDetails', N'U') IS NULL
CREATE TABLE sales.SalesOrderDetails(
    SalesOrderDetailID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesOrderDetails PRIMARY KEY,
    SalesOrderID       INT NOT NULL CONSTRAINT FK_SalesOrderDetails_Header REFERENCES sales.SalesOrders(SalesOrderID) ON DELETE CASCADE,
    LineNumber         INT NOT NULL,
    ProductID          INT NOT NULL CONSTRAINT FK_SalesOrderDetails_Product REFERENCES sales.Products(ProductID),
    Description        NVARCHAR(300) NULL,
    Quantity           DECIMAL(18,3) NOT NULL,
    UnitPrice          DECIMAL(18,2) NOT NULL,
    DiscountPercent    DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SOD_Disc DEFAULT (0),
    DiscountAmount     DECIMAL(18,2) NOT NULL CONSTRAINT DF_SOD_DiscAmt DEFAULT (0),
    TaxPercent         DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SOD_Tax DEFAULT (0),
    TaxAmount          DECIMAL(18,2) NOT NULL CONSTRAINT DF_SOD_TaxAmt DEFAULT (0),
    LineTotal          DECIMAL(18,2) NOT NULL,
    DeliveredQuantity  DECIMAL(18,3) NOT NULL CONSTRAINT DF_SOD_Delivered DEFAULT (0),
    InvoicedQuantity   DECIMAL(18,3) NOT NULL CONSTRAINT DF_SOD_Invoiced DEFAULT (0),
    CONSTRAINT CK_SOD_Values CHECK (Quantity > 0 AND UnitPrice >= 0 AND DiscountPercent BETWEEN 0 AND 100 AND TaxPercent BETWEEN 0 AND 100),
    CONSTRAINT CK_SOD_Fulfilment CHECK (DeliveredQuantity >= 0 AND DeliveredQuantity <= Quantity AND InvoicedQuantity >= 0 AND InvoicedQuantity <= Quantity)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_SalesQuotations_ConvertedOrder')
    ALTER TABLE sales.SalesQuotations ADD CONSTRAINT FK_SalesQuotations_ConvertedOrder FOREIGN KEY (ConvertedOrderID) REFERENCES sales.SalesOrders(SalesOrderID);
GO

/* ---------------------------------------------------------------- Deliveries */
IF OBJECT_ID(N'sales.Deliveries', N'U') IS NULL
CREATE TABLE sales.Deliveries(
    DeliveryID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Deliveries PRIMARY KEY,
    DeliveryNumber  NVARCHAR(30) NOT NULL CONSTRAINT UQ_Deliveries_Number UNIQUE,
    DeliveryDate    DATE NOT NULL,
    SalesOrderID    INT NOT NULL CONSTRAINT FK_Deliveries_Orders REFERENCES sales.SalesOrders(SalesOrderID),
    CustomerID      INT NOT NULL CONSTRAINT FK_Deliveries_Customers REFERENCES sales.Customers(CustomerID),
    ShippingAddress NVARCHAR(500) NULL,
    CarrierName     NVARCHAR(100) NULL,
    VehicleNumber   NVARCHAR(50)  NULL,
    TrackingNumber  NVARCHAR(100) NULL,
    Status          NVARCHAR(20) NOT NULL CONSTRAINT DF_Deliveries_Status DEFAULT ('Delivered'),   -- Delivered, Cancelled
    Notes           NVARCHAR(500) NULL,
    CreatedDate     DATETIME NOT NULL CONSTRAINT DF_Deliveries_Created DEFAULT (GETDATE()),
    CreatedBy       UNIQUEIDENTIFIER NULL,
    UpdatedDate     DATETIME NULL,
    UpdatedBy       UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_Deliveries_Status CHECK (Status IN ('Delivered','Cancelled'))
);
GO
IF OBJECT_ID(N'sales.DeliveryDetails', N'U') IS NULL
CREATE TABLE sales.DeliveryDetails(
    DeliveryDetailID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DeliveryDetails PRIMARY KEY,
    DeliveryID         INT NOT NULL CONSTRAINT FK_DeliveryDetails_Header REFERENCES sales.Deliveries(DeliveryID) ON DELETE CASCADE,
    SalesOrderDetailID INT NOT NULL CONSTRAINT FK_DeliveryDetails_OrderLine REFERENCES sales.SalesOrderDetails(SalesOrderDetailID),
    ProductID          INT NOT NULL CONSTRAINT FK_DeliveryDetails_Product REFERENCES sales.Products(ProductID),
    Quantity           DECIMAL(18,3) NOT NULL CONSTRAINT CK_DeliveryDetails_Qty CHECK (Quantity > 0)
);
GO

/* ---------------------------------------------------------------- Invoices */
IF OBJECT_ID(N'sales.SalesInvoices', N'U') IS NULL
CREATE TABLE sales.SalesInvoices(
    InvoiceID            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesInvoices PRIMARY KEY,
    InvoiceNumber        NVARCHAR(30) NOT NULL CONSTRAINT UQ_SalesInvoices_Number UNIQUE,
    InvoiceDate          DATE NOT NULL,
    DueDate              DATE NOT NULL,
    CustomerID           INT NOT NULL CONSTRAINT FK_SalesInvoices_Customers REFERENCES sales.Customers(CustomerID),
    SalesOrderID         INT NULL CONSTRAINT FK_SalesInvoices_Orders REFERENCES sales.SalesOrders(SalesOrderID),
    SalespersonID        INT NULL CONSTRAINT FK_SalesInvoices_Salesperson REFERENCES sales.Salespersons(SalespersonID),
    OrganizationID       INT NOT NULL CONSTRAINT FK_SalesInvoices_Org REFERENCES Account.Organizations(OrganizationID),
    ProjectID            INT NOT NULL CONSTRAINT FK_SalesInvoices_Project REFERENCES Account.Projects(ProjectID),
    CustomerPONumber     NVARCHAR(50) NULL,
    BillingAddress       NVARCHAR(500) NULL,
    Status               NVARCHAR(20) NOT NULL CONSTRAINT DF_SalesInvoices_Status DEFAULT ('Draft'),  -- Draft, Posted, PartiallyPaid, Paid, Cancelled
    SubTotal             DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Sub DEFAULT (0),
    LineDiscountAmount   DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_LD DEFAULT (0),
    HeaderDiscountAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_HD DEFAULT (0),
    TaxAmount            DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Tax DEFAULT (0),
    ShippingCharge       DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Ship DEFAULT (0),
    TotalAmount          DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Total DEFAULT (0),
    PaidAmount           DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Paid DEFAULT (0),     -- allocated receipts
    CreditedAmount       DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesInvoices_Credited DEFAULT (0), -- allocated credit notes
    BalanceDue           AS (TotalAmount - PaidAmount - CreditedAmount) PERSISTED,
    TransactionID        BIGINT NULL CONSTRAINT FK_SalesInvoices_Transactions REFERENCES Account.Transactions(TransactionID),
    Notes                NVARCHAR(1000) NULL,
    IsDeleted            BIT NOT NULL CONSTRAINT DF_SalesInvoices_Del DEFAULT (0),
    PostedDate           DATETIME NULL,
    PostedBy             UNIQUEIDENTIFIER NULL,
    CancelledDate        DATETIME NULL,
    CancelledBy          UNIQUEIDENTIFIER NULL,
    CancelReason         NVARCHAR(300) NULL,
    CreatedDate          DATETIME NOT NULL CONSTRAINT DF_SalesInvoices_Created DEFAULT (GETDATE()),
    CreatedBy            UNIQUEIDENTIFIER NULL,
    UpdatedDate          DATETIME NULL,
    UpdatedBy            UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_SalesInvoices_Status CHECK (Status IN ('Draft','Posted','PartiallyPaid','Paid','Cancelled')),
    CONSTRAINT CK_SalesInvoices_Amounts CHECK (PaidAmount >= 0 AND CreditedAmount >= 0 AND PaidAmount + CreditedAmount <= TotalAmount),
    CONSTRAINT CK_SalesInvoices_Dates CHECK (DueDate >= InvoiceDate)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesInvoices_Customer')
    CREATE INDEX IX_SalesInvoices_Customer ON sales.SalesInvoices(CustomerID, InvoiceDate) INCLUDE (Status, TotalAmount, PaidAmount, CreditedAmount, DueDate);
GO
IF OBJECT_ID(N'sales.SalesInvoiceDetails', N'U') IS NULL
CREATE TABLE sales.SalesInvoiceDetails(
    InvoiceDetailID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesInvoiceDetails PRIMARY KEY,
    InvoiceID          INT NOT NULL CONSTRAINT FK_SalesInvoiceDetails_Header REFERENCES sales.SalesInvoices(InvoiceID) ON DELETE CASCADE,
    LineNumber         INT NOT NULL,
    SalesOrderDetailID INT NULL CONSTRAINT FK_SalesInvoiceDetails_OrderLine REFERENCES sales.SalesOrderDetails(SalesOrderDetailID),
    ProductID          INT NOT NULL CONSTRAINT FK_SalesInvoiceDetails_Product REFERENCES sales.Products(ProductID),
    Description        NVARCHAR(300) NULL,
    Quantity           DECIMAL(18,3) NOT NULL,
    UnitPrice          DECIMAL(18,2) NOT NULL,
    DiscountPercent    DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SID_Disc DEFAULT (0),
    DiscountAmount     DECIMAL(18,2) NOT NULL CONSTRAINT DF_SID_DiscAmt DEFAULT (0),
    TaxPercent         DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SID_Tax DEFAULT (0),
    TaxAmount          DECIMAL(18,2) NOT NULL CONSTRAINT DF_SID_TaxAmt DEFAULT (0),
    LineTotal          DECIMAL(18,2) NOT NULL,
    RevenueAccountID   INT NULL CONSTRAINT FK_SalesInvoiceDetails_Revenue REFERENCES Account.Accounts(AccountID),
    CONSTRAINT CK_SID_Values CHECK (Quantity > 0 AND UnitPrice >= 0 AND DiscountPercent BETWEEN 0 AND 100 AND TaxPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Customer payments (receipts) */
IF OBJECT_ID(N'sales.CustomerPayments', N'U') IS NULL
CREATE TABLE sales.CustomerPayments(
    PaymentID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerPayments PRIMARY KEY,
    PaymentNumber    NVARCHAR(30) NOT NULL CONSTRAINT UQ_CustomerPayments_Number UNIQUE,
    PaymentDate      DATE NOT NULL,
    CustomerID       INT NOT NULL CONSTRAINT FK_CustomerPayments_Customers REFERENCES sales.Customers(CustomerID),
    Amount           DECIMAL(18,2) NOT NULL,
    AllocatedAmount  DECIMAL(18,2) NOT NULL CONSTRAINT DF_CustomerPayments_Alloc DEFAULT (0),
    UnallocatedAmount AS (Amount - AllocatedAmount) PERSISTED,
    PaymentMethod    NVARCHAR(20) NOT NULL CONSTRAINT DF_CustomerPayments_Method DEFAULT ('Cash'),  -- Cash, Bank, Cheque, Card, MobileBanking
    DepositAccountID INT NOT NULL CONSTRAINT FK_CustomerPayments_Deposit REFERENCES Account.Accounts(AccountID),
    ReferenceNumber  NVARCHAR(100) NULL,
    ChequeNumber     NVARCHAR(50) NULL,
    ChequeDate       DATE NULL,
    OrganizationID   INT NOT NULL CONSTRAINT FK_CustomerPayments_Org REFERENCES Account.Organizations(OrganizationID),
    ProjectID        INT NOT NULL CONSTRAINT FK_CustomerPayments_Project REFERENCES Account.Projects(ProjectID),
    Status           NVARCHAR(20) NOT NULL CONSTRAINT DF_CustomerPayments_Status DEFAULT ('Posted'),   -- Posted, Cancelled
    TransactionID    BIGINT NULL CONSTRAINT FK_CustomerPayments_Transactions REFERENCES Account.Transactions(TransactionID),
    Notes            NVARCHAR(500) NULL,
    CancelledDate    DATETIME NULL,
    CancelledBy      UNIQUEIDENTIFIER NULL,
    CancelReason     NVARCHAR(300) NULL,
    CreatedDate      DATETIME NOT NULL CONSTRAINT DF_CustomerPayments_Created DEFAULT (GETDATE()),
    CreatedBy        UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_CustomerPayments_Amount CHECK (Amount > 0 AND AllocatedAmount >= 0 AND AllocatedAmount <= Amount),
    CONSTRAINT CK_CustomerPayments_Method CHECK (PaymentMethod IN ('Cash','Bank','Cheque','Card','MobileBanking')),
    CONSTRAINT CK_CustomerPayments_Status CHECK (Status IN ('Posted','Cancelled'))
);
GO

/* ---------------------------------------------------------------- Sales returns / credit notes */
IF OBJECT_ID(N'sales.SalesReturns', N'U') IS NULL
CREATE TABLE sales.SalesReturns(
    SalesReturnID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesReturns PRIMARY KEY,
    ReturnNumber    NVARCHAR(30) NOT NULL CONSTRAINT UQ_SalesReturns_Number UNIQUE,
    ReturnDate      DATE NOT NULL,
    CustomerID      INT NOT NULL CONSTRAINT FK_SalesReturns_Customers REFERENCES sales.Customers(CustomerID),
    InvoiceID       INT NULL CONSTRAINT FK_SalesReturns_Invoices REFERENCES sales.SalesInvoices(InvoiceID),
    ReturnType      NVARCHAR(20) NOT NULL CONSTRAINT DF_SalesReturns_Type DEFAULT ('GoodsReturn'),   -- GoodsReturn, PriceAdjustment
    Reason          NVARCHAR(300) NULL,
    OrganizationID  INT NOT NULL CONSTRAINT FK_SalesReturns_Org REFERENCES Account.Organizations(OrganizationID),
    ProjectID       INT NOT NULL CONSTRAINT FK_SalesReturns_Project REFERENCES Account.Projects(ProjectID),
    Status          NVARCHAR(20) NOT NULL CONSTRAINT DF_SalesReturns_Status DEFAULT ('Draft'),   -- Draft, Posted, Cancelled
    SubTotal        DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesReturns_Sub DEFAULT (0),
    TaxAmount       DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesReturns_Tax DEFAULT (0),
    TotalAmount     DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesReturns_Total DEFAULT (0),
    AllocatedAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_SalesReturns_Alloc DEFAULT (0),
    TransactionID   BIGINT NULL CONSTRAINT FK_SalesReturns_Transactions REFERENCES Account.Transactions(TransactionID),
    Notes           NVARCHAR(500) NULL,
    IsDeleted       BIT NOT NULL CONSTRAINT DF_SalesReturns_Del DEFAULT (0),
    PostedDate      DATETIME NULL,
    PostedBy        UNIQUEIDENTIFIER NULL,
    CancelledDate   DATETIME NULL,
    CancelledBy     UNIQUEIDENTIFIER NULL,
    CreatedDate     DATETIME NOT NULL CONSTRAINT DF_SalesReturns_Created DEFAULT (GETDATE()),
    CreatedBy       UNIQUEIDENTIFIER NULL,
    UpdatedDate     DATETIME NULL,
    UpdatedBy       UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_SalesReturns_Type CHECK (ReturnType IN ('GoodsReturn','PriceAdjustment')),
    CONSTRAINT CK_SalesReturns_Status CHECK (Status IN ('Draft','Posted','Cancelled')),
    CONSTRAINT CK_SalesReturns_Alloc CHECK (AllocatedAmount >= 0 AND AllocatedAmount <= TotalAmount)
);
GO
IF OBJECT_ID(N'sales.SalesReturnDetails', N'U') IS NULL
CREATE TABLE sales.SalesReturnDetails(
    SalesReturnDetailID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesReturnDetails PRIMARY KEY,
    SalesReturnID       INT NOT NULL CONSTRAINT FK_SalesReturnDetails_Header REFERENCES sales.SalesReturns(SalesReturnID) ON DELETE CASCADE,
    LineNumber          INT NOT NULL,
    InvoiceDetailID     INT NULL CONSTRAINT FK_SalesReturnDetails_InvoiceLine REFERENCES sales.SalesInvoiceDetails(InvoiceDetailID),
    ProductID           INT NOT NULL CONSTRAINT FK_SalesReturnDetails_Product REFERENCES sales.Products(ProductID),
    Description         NVARCHAR(300) NULL,
    Quantity            DECIMAL(18,3) NOT NULL,
    UnitPrice           DECIMAL(18,2) NOT NULL,
    DiscountPercent     DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SRD_Disc DEFAULT (0),
    DiscountAmount      DECIMAL(18,2) NOT NULL CONSTRAINT DF_SRD_DiscAmt DEFAULT (0),
    TaxPercent          DECIMAL(5,2)  NOT NULL CONSTRAINT DF_SRD_Tax DEFAULT (0),
    TaxAmount           DECIMAL(18,2) NOT NULL CONSTRAINT DF_SRD_TaxAmt DEFAULT (0),
    LineTotal           DECIMAL(18,2) NOT NULL,
    CONSTRAINT CK_SRD_Values CHECK (Quantity > 0 AND UnitPrice >= 0 AND TaxPercent BETWEEN 0 AND 100)
);
GO

/* ---------------------------------------------------------------- Allocations */
IF OBJECT_ID(N'sales.PaymentAllocations', N'U') IS NULL
CREATE TABLE sales.PaymentAllocations(
    AllocationID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaymentAllocations PRIMARY KEY,
    PaymentID      INT NULL CONSTRAINT FK_PaymentAllocations_Payments REFERENCES sales.CustomerPayments(PaymentID),
    SalesReturnID  INT NULL CONSTRAINT FK_PaymentAllocations_Returns REFERENCES sales.SalesReturns(SalesReturnID),
    InvoiceID      INT NOT NULL CONSTRAINT FK_PaymentAllocations_Invoices REFERENCES sales.SalesInvoices(InvoiceID),
    Amount         DECIMAL(18,2) NOT NULL CONSTRAINT CK_PaymentAllocations_Amount CHECK (Amount > 0),
    AllocationDate DATE NOT NULL,
    IsActive       BIT NOT NULL CONSTRAINT DF_PaymentAllocations_Active DEFAULT (1),
    CreatedDate    DATETIME NOT NULL CONSTRAINT DF_PaymentAllocations_Created DEFAULT (GETDATE()),
    CreatedBy      UNIQUEIDENTIFIER NULL,
    CONSTRAINT CK_PaymentAllocations_Source CHECK ((PaymentID IS NOT NULL AND SalesReturnID IS NULL) OR (PaymentID IS NULL AND SalesReturnID IS NOT NULL))
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_PaymentAllocations_Invoice')
    CREATE INDEX IX_PaymentAllocations_Invoice ON sales.PaymentAllocations(InvoiceID) INCLUDE (Amount, IsActive);
GO

/* ---------------------------------------------------------------- Commissions */
IF OBJECT_ID(N'sales.SalesCommissions', N'U') IS NULL
CREATE TABLE sales.SalesCommissions(
    CommissionID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SalesCommissions PRIMARY KEY,
    SalespersonID     INT NOT NULL CONSTRAINT FK_SalesCommissions_Salesperson REFERENCES sales.Salespersons(SalespersonID),
    InvoiceID         INT NOT NULL CONSTRAINT FK_SalesCommissions_Invoice REFERENCES sales.SalesInvoices(InvoiceID),
    BaseAmount        DECIMAL(18,2) NOT NULL,     -- invoice amount excluding tax & shipping, net of credit notes
    CommissionPercent DECIMAL(5,2)  NOT NULL,
    CommissionAmount  DECIMAL(18,2) NOT NULL,
    Status            NVARCHAR(20)  NOT NULL CONSTRAINT DF_SalesCommissions_Status DEFAULT ('Pending'),  -- Pending, Approved, Transferred, Cancelled
    PayrollPeriodID   INT NULL CONSTRAINT FK_SalesCommissions_Period REFERENCES payroll.PayrollPeriods(PeriodId),
    BonusEntryID      INT NULL CONSTRAINT FK_SalesCommissions_Bonus REFERENCES payroll.BonusEntries(BonusId),
    ApprovedBy        UNIQUEIDENTIFIER NULL,
    ApprovedOn        DATETIME NULL,
    CreatedDate       DATETIME NOT NULL CONSTRAINT DF_SalesCommissions_Created DEFAULT (GETDATE()),
    CreatedBy         UNIQUEIDENTIFIER NULL,
    CONSTRAINT UQ_SalesCommissions_Invoice UNIQUE (InvoiceID),
    CONSTRAINT CK_SalesCommissions_Status CHECK (Status IN ('Pending','Approved','Transferred','Cancelled'))
);
GO

/* =====================================================================================
   Views
   ===================================================================================== */

-- Customer statement lines. Debit = increases what the customer owes.
CREATE OR ALTER VIEW sales.vw_CustomerLedger
AS
SELECT c.CustomerID, ISNULL(c.OpeningBalanceDate, CAST(c.CreatedDate AS DATE)) AS EntryDate,
       'Opening' AS EntryType, CAST(NULL AS INT) AS DocumentID, CAST('Opening balance' AS NVARCHAR(60)) AS DocumentNumber,
       CAST('Opening balance' AS NVARCHAR(300)) AS Description,
       CASE WHEN c.OpeningBalance > 0 THEN c.OpeningBalance ELSE 0 END AS Debit,
       CASE WHEN c.OpeningBalance < 0 THEN -c.OpeningBalance ELSE 0 END AS Credit,
       0 AS SortOrder
FROM sales.Customers c
WHERE c.OpeningBalance <> 0 AND c.IsDeleted = 0
UNION ALL
SELECT i.CustomerID, i.InvoiceDate, 'Invoice', i.InvoiceID, i.InvoiceNumber,
       CONCAT('Invoice ', i.InvoiceNumber, CASE WHEN i.CustomerPONumber IS NOT NULL THEN ' / PO ' + i.CustomerPONumber ELSE '' END),
       i.TotalAmount, 0, 1
FROM sales.SalesInvoices i
WHERE i.Status IN ('Posted','PartiallyPaid','Paid') AND i.IsDeleted = 0
UNION ALL
SELECT p.CustomerID, p.PaymentDate, 'Payment', p.PaymentID, p.PaymentNumber,
       CONCAT('Payment ', p.PaymentMethod, CASE WHEN p.ReferenceNumber IS NOT NULL THEN ' - ' + p.ReferenceNumber ELSE '' END),
       0, p.Amount, 2
FROM sales.CustomerPayments p
WHERE p.Status = 'Posted'
UNION ALL
SELECT r.CustomerID, r.ReturnDate, 'CreditNote', r.SalesReturnID, r.ReturnNumber,
       CONCAT('Credit note (', r.ReturnType, ')', CASE WHEN r.Reason IS NOT NULL THEN ' - ' + r.Reason ELSE '' END),
       0, r.TotalAmount, 3
FROM sales.SalesReturns r
WHERE r.Status = 'Posted' AND r.IsDeleted = 0;
GO

CREATE OR ALTER VIEW sales.vw_CustomerBalances
AS
SELECT c.CustomerID, c.CustomerCode, c.CustomerName, c.CreditLimit,
       ISNULL(SUM(l.Debit), 0) AS TotalDebit,
       ISNULL(SUM(l.Credit), 0) AS TotalCredit,
       ISNULL(SUM(l.Debit - l.Credit), 0) AS Balance
FROM sales.Customers c
LEFT JOIN sales.vw_CustomerLedger l ON l.CustomerID = c.CustomerID
WHERE c.IsDeleted = 0
GROUP BY c.CustomerID, c.CustomerCode, c.CustomerName, c.CreditLimit;
GO

CREATE OR ALTER VIEW sales.vw_InvoiceOutstanding
AS
SELECT i.InvoiceID, i.InvoiceNumber, i.InvoiceDate, i.DueDate, i.CustomerID, c.CustomerCode, c.CustomerName,
       i.OrganizationID, i.ProjectID, i.SalespersonID,
       i.TotalAmount, i.PaidAmount, i.CreditedAmount, i.BalanceDue,
       DATEDIFF(DAY, i.DueDate, CAST(GETDATE() AS DATE)) AS DaysOverdue,
       CASE WHEN DATEDIFF(DAY, i.DueDate, CAST(GETDATE() AS DATE)) <= 0  THEN 'Current'
            WHEN DATEDIFF(DAY, i.DueDate, CAST(GETDATE() AS DATE)) <= 30 THEN '1-30'
            WHEN DATEDIFF(DAY, i.DueDate, CAST(GETDATE() AS DATE)) <= 60 THEN '31-60'
            WHEN DATEDIFF(DAY, i.DueDate, CAST(GETDATE() AS DATE)) <= 90 THEN '61-90'
            ELSE '90+' END AS AgingBucket
FROM sales.SalesInvoices i
INNER JOIN sales.Customers c ON c.CustomerID = i.CustomerID
WHERE i.Status IN ('Posted','PartiallyPaid') AND i.IsDeleted = 0 AND i.BalanceDue > 0;
GO

PRINT 'Script 03 (Sales module) completed.';
GO
