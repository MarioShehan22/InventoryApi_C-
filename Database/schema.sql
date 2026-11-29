-- ============================================================================
-- Inventory API
-- ============================================================================

CREATE DATABASE IF NOT EXISTS inventory_system_db CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE inventory_system_db;

-- ---------------------------------------------------------------- catalogue
CREATE TABLE IF NOT EXISTS Categories (
    Id          INT NOT NULL AUTO_INCREMENT,
    Name        VARCHAR(100) NOT NULL,
    Description VARCHAR(300) NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Categories_Name (Name)
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS Suppliers (
    Id          INT NOT NULL AUTO_INCREMENT,
    Name        VARCHAR(150) NOT NULL,
    ContactName VARCHAR(100) NULL,
    Email       VARCHAR(150) NULL,
    Phone       VARCHAR(30)  NULL,
    Address     VARCHAR(300) NULL,
    PRIMARY KEY (Id)
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS Customers (
    Id        INT NOT NULL AUTO_INCREMENT,
    Name      VARCHAR(150) NOT NULL,
    Email     VARCHAR(150) NULL,
    Phone     VARCHAR(30)  NULL,
    Address   VARCHAR(300) NULL,
    TaxId     VARCHAR(50)  NULL,
    CreatedAt DATETIME(6)  NOT NULL,
    PRIMARY KEY (Id)
) CHARACTER SET utf8mb4;

-- -------------------------------------------------------------------- users
CREATE TABLE IF NOT EXISTS Users (
    Id               INT NOT NULL AUTO_INCREMENT,
    Username         VARCHAR(50)  NOT NULL,
    PasswordHash     VARCHAR(100) NOT NULL,          -- BCrypt hash
    FullName         VARCHAR(100) NOT NULL,
    Role             VARCHAR(20)  NOT NULL,          -- 'Admin' or 'Staff'
    IsActive         TINYINT(1)   NOT NULL,
    FailedLoginCount INT          NOT NULL,
    LockoutEnd       DATETIME(6)  NULL,              -- account locked while this is in the future (UTC)
    LastLoginAt      DATETIME(6)  NULL,
    CreatedAt        DATETIME(6)  NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Users_Username (Username)
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS RefreshTokens (
    Id                  INT NOT NULL AUTO_INCREMENT,
    UserId              INT NOT NULL,
    TokenHash           VARCHAR(64) NOT NULL,        -- SHA-256 of the token (the token itself is never stored)
    CreatedAt           DATETIME(6) NOT NULL,
    ExpiresAt           DATETIME(6) NOT NULL,
    CreatedByIp         VARCHAR(45) NULL,
    RevokedAt           DATETIME(6) NULL,
    ReplacedByTokenHash VARCHAR(64) NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_RefreshTokens_TokenHash (TokenHash),
    KEY IX_RefreshTokens_UserId (UserId),
    CONSTRAINT FK_RefreshTokens_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
) CHARACTER SET utf8mb4;

-- ----------------------------------------------------------------- products
CREATE TABLE IF NOT EXISTS Products (
    Id              INT NOT NULL AUTO_INCREMENT,
    Sku             VARCHAR(50)   NOT NULL,
    Barcode         VARCHAR(64)   NULL,
    Name            VARCHAR(150)  NOT NULL,
    Description     VARCHAR(500)  NULL,
    CategoryId      INT NOT NULL,
    SupplierId      INT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL,          -- selling price
    CostPrice       DECIMAL(18,2) NOT NULL,          -- purchase cost
    QuantityInStock INT           NOT NULL,          -- total over all batches
    ReorderLevel    INT           NOT NULL,
    TrackBatches    TINYINT(1)    NOT NULL,          -- 1 = stock is held in batches with expiry dates
    CreatedAt       DATETIME(6)   NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Products_Sku (Sku),
    UNIQUE KEY IX_Products_Barcode (Barcode),        -- many NULL barcodes are allowed
    KEY IX_Products_CategoryId (CategoryId),
    KEY IX_Products_SupplierId (SupplierId),
    CONSTRAINT FK_Products_Categories_CategoryId FOREIGN KEY (CategoryId) REFERENCES Categories (Id) ON DELETE RESTRICT,
    CONSTRAINT FK_Products_Suppliers_SupplierId  FOREIGN KEY (SupplierId) REFERENCES Suppliers (Id)  ON DELETE SET NULL
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS ProductBatches (
    Id          INT NOT NULL AUTO_INCREMENT,
    ProductId   INT NOT NULL,
    BatchNumber VARCHAR(50) NOT NULL,
    ExpiryDate  DATE        NULL,
    Quantity    INT         NOT NULL,                -- remaining quantity in this batch
    ReceivedAt  DATETIME(6) NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_ProductBatches_ProductId_BatchNumber (ProductId, BatchNumber),
    KEY IX_ProductBatches_ExpiryDate (ExpiryDate),
    CONSTRAINT FK_ProductBatches_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE
) CHARACTER SET utf8mb4;

-- Type: 1 = StockIn, 2 = StockOut, 3 = Adjustment (Quantity = the NEW total)
-- ReferenceType: Manual, PurchaseOrder, SalesOrder, StockTake
CREATE TABLE IF NOT EXISTS StockTransactions (
    Id            INT NOT NULL AUTO_INCREMENT,
    ProductId     INT NOT NULL,
    BatchId       INT NULL,
    Type          INT NOT NULL,
    Quantity      INT NOT NULL,
    Note          VARCHAR(300) NULL,
    ReferenceType VARCHAR(30)  NULL,
    ReferenceId   INT NULL,
    PerformedBy   VARCHAR(50)  NULL,
    CreatedAt     DATETIME(6)  NOT NULL,
    PRIMARY KEY (Id),
    KEY IX_StockTransactions_ProductId (ProductId),
    KEY IX_StockTransactions_BatchId (BatchId),
    KEY IX_StockTransactions_CreatedAt (CreatedAt),
    KEY IX_StockTransactions_ReferenceType_ReferenceId (ReferenceType, ReferenceId),
    CONSTRAINT FK_StockTransactions_Products_ProductId     FOREIGN KEY (ProductId) REFERENCES Products (Id)       ON DELETE CASCADE,
    CONSTRAINT FK_StockTransactions_ProductBatches_BatchId FOREIGN KEY (BatchId)   REFERENCES ProductBatches (Id) ON DELETE SET NULL
) CHARACTER SET utf8mb4;

-- ----------------------------------------------------------- purchase orders
-- Status: 1 = Draft, 2 = Ordered, 3 = PartiallyReceived, 4 = Received, 5 = Cancelled
CREATE TABLE IF NOT EXISTS PurchaseOrders (
    Id           INT NOT NULL AUTO_INCREMENT,
    Number       VARCHAR(30) NOT NULL,
    SupplierId   INT NOT NULL,
    Status       INT NOT NULL,
    OrderDate    DATETIME(6) NOT NULL,
    ExpectedDate DATE        NULL,
    Note         VARCHAR(500) NULL,
    CreatedBy    VARCHAR(50)  NULL,
    CreatedAt    DATETIME(6)  NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_PurchaseOrders_Number (Number),
    KEY IX_PurchaseOrders_SupplierId (SupplierId),
    CONSTRAINT FK_PurchaseOrders_Suppliers_SupplierId FOREIGN KEY (SupplierId) REFERENCES Suppliers (Id) ON DELETE RESTRICT
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS PurchaseOrderLines (
    Id               INT NOT NULL AUTO_INCREMENT,
    PurchaseOrderId  INT NOT NULL,
    ProductId        INT NOT NULL,
    QuantityOrdered  INT NOT NULL,
    QuantityReceived INT NOT NULL,
    UnitCost         DECIMAL(18,2) NOT NULL,
    PRIMARY KEY (Id),
    KEY IX_PurchaseOrderLines_PurchaseOrderId (PurchaseOrderId),
    KEY IX_PurchaseOrderLines_ProductId (ProductId),
    CONSTRAINT FK_PurchaseOrderLines_PurchaseOrders_PurchaseOrderId FOREIGN KEY (PurchaseOrderId) REFERENCES PurchaseOrders (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PurchaseOrderLines_Products_ProductId             FOREIGN KEY (ProductId)       REFERENCES Products (Id)       ON DELETE RESTRICT
) CHARACTER SET utf8mb4;

-- -------------------------------------------------- sales orders and invoices
-- Status: 1 = Draft, 2 = Confirmed, 3 = Cancelled
CREATE TABLE IF NOT EXISTS SalesOrders (
    Id             INT NOT NULL AUTO_INCREMENT,
    Number         VARCHAR(30) NOT NULL,
    CustomerId     INT NULL,
    Status         INT NOT NULL,
    OrderDate      DATETIME(6) NOT NULL,
    Note           VARCHAR(500) NULL,
    DiscountAmount DECIMAL(18,2) NOT NULL,
    TaxRate        DECIMAL(5,2)  NOT NULL,           -- percent, e.g. 8.00
    CreatedBy      VARCHAR(50)   NULL,
    CreatedAt      DATETIME(6)   NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_SalesOrders_Number (Number),
    KEY IX_SalesOrders_CustomerId (CustomerId),
    CONSTRAINT FK_SalesOrders_Customers_CustomerId FOREIGN KEY (CustomerId) REFERENCES Customers (Id) ON DELETE SET NULL
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS SalesOrderLines (
    Id           INT NOT NULL AUTO_INCREMENT,
    SalesOrderId INT NOT NULL,
    ProductId    INT NOT NULL,
    Quantity     INT NOT NULL,
    UnitPrice    DECIMAL(18,2) NOT NULL,
    UnitCost     DECIMAL(18,2) NOT NULL,             -- cost snapshot taken when the order is confirmed
    PRIMARY KEY (Id),
    KEY IX_SalesOrderLines_SalesOrderId (SalesOrderId),
    KEY IX_SalesOrderLines_ProductId (ProductId),
    CONSTRAINT FK_SalesOrderLines_SalesOrders_SalesOrderId FOREIGN KEY (SalesOrderId) REFERENCES SalesOrders (Id) ON DELETE CASCADE,
    CONSTRAINT FK_SalesOrderLines_Products_ProductId       FOREIGN KEY (ProductId)    REFERENCES Products (Id)    ON DELETE RESTRICT
) CHARACTER SET utf8mb4;

-- Status: 1 = Unpaid, 2 = PartiallyPaid, 3 = Paid, 4 = Cancelled
CREATE TABLE IF NOT EXISTS Invoices (
    Id             INT NOT NULL AUTO_INCREMENT,
    Number         VARCHAR(30) NOT NULL,
    SalesOrderId   INT NOT NULL,
    CustomerId     INT NULL,
    IssueDate      DATETIME(6) NOT NULL,
    DueDate        DATE        NOT NULL,
    SubTotal       DECIMAL(18,2) NOT NULL,
    DiscountAmount DECIMAL(18,2) NOT NULL,
    TaxRate        DECIMAL(5,2)  NOT NULL,
    TaxAmount      DECIMAL(18,2) NOT NULL,
    Total          DECIMAL(18,2) NOT NULL,
    AmountPaid     DECIMAL(18,2) NOT NULL,
    Status         INT NOT NULL,
    CreatedAt      DATETIME(6) NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Invoices_Number (Number),
    UNIQUE KEY IX_Invoices_SalesOrderId (SalesOrderId),   -- one invoice per sales order
    KEY IX_Invoices_CustomerId (CustomerId),
    CONSTRAINT FK_Invoices_SalesOrders_SalesOrderId FOREIGN KEY (SalesOrderId) REFERENCES SalesOrders (Id) ON DELETE RESTRICT,
    CONSTRAINT FK_Invoices_Customers_CustomerId     FOREIGN KEY (CustomerId)   REFERENCES Customers (Id)   ON DELETE SET NULL
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS Payments (
    Id         INT NOT NULL AUTO_INCREMENT,
    InvoiceId  INT NOT NULL,
    Amount     DECIMAL(18,2) NOT NULL,
    Method     VARCHAR(50)   NOT NULL,
    Reference  VARCHAR(100)  NULL,
    PaidAt     DATETIME(6)   NOT NULL,
    ReceivedBy VARCHAR(50)   NULL,
    PRIMARY KEY (Id),
    KEY IX_Payments_InvoiceId (InvoiceId),
    CONSTRAINT FK_Payments_Invoices_InvoiceId FOREIGN KEY (InvoiceId) REFERENCES Invoices (Id) ON DELETE CASCADE
) CHARACTER SET utf8mb4;

-- ---------------------------------------------------------------- stock takes
-- Status: 1 = Open, 2 = Completed, 3 = Cancelled
CREATE TABLE IF NOT EXISTS StockTakes (
    Id          INT NOT NULL AUTO_INCREMENT,
    Number      VARCHAR(30) NOT NULL,
    Status      INT NOT NULL,
    Note        VARCHAR(500) NULL,
    CreatedBy   VARCHAR(50)  NULL,
    CreatedAt   DATETIME(6)  NOT NULL,
    CompletedAt DATETIME(6)  NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_StockTakes_Number (Number)
) CHARACTER SET utf8mb4;

CREATE TABLE IF NOT EXISTS StockTakeLines (
    Id              INT NOT NULL AUTO_INCREMENT,
    StockTakeId     INT NOT NULL,
    ProductId       INT NOT NULL,
    BatchId         INT NULL,                        -- set for batch-tracked products (one line per batch)
    SystemQuantity  INT NOT NULL,                    -- expected quantity when the count started
    CountedQuantity INT NULL,                        -- NULL until counted
    Variance        INT NULL,                        -- counted - system, filled in on completion
    PRIMARY KEY (Id),
    KEY IX_StockTakeLines_StockTakeId (StockTakeId),
    KEY IX_StockTakeLines_ProductId (ProductId),
    KEY IX_StockTakeLines_BatchId (BatchId),
    CONSTRAINT FK_StockTakeLines_StockTakes_StockTakeId     FOREIGN KEY (StockTakeId) REFERENCES StockTakes (Id)     ON DELETE CASCADE,
    CONSTRAINT FK_StockTakeLines_Products_ProductId         FOREIGN KEY (ProductId)   REFERENCES Products (Id)       ON DELETE CASCADE,
    CONSTRAINT FK_StockTakeLines_ProductBatches_BatchId     FOREIGN KEY (BatchId)     REFERENCES ProductBatches (Id) ON DELETE SET NULL
) CHARACTER SET utf8mb4;

-- -------------------------------------------------------------------- alerts
-- Type: 1 = LowStock, 2 = ExpiringSoon, 3 = Expired   (open alert = ResolvedAt IS NULL)
CREATE TABLE IF NOT EXISTS Alerts (
    Id             INT NOT NULL AUTO_INCREMENT,
    Type           INT NOT NULL,
    ProductId      INT NOT NULL,
    BatchId        INT NULL,
    Message        VARCHAR(300) NOT NULL,
    CreatedAt      DATETIME(6)  NOT NULL,
    NotifiedAt     DATETIME(6)  NULL,
    AcknowledgedAt DATETIME(6)  NULL,
    AcknowledgedBy VARCHAR(50)  NULL,
    ResolvedAt     DATETIME(6)  NULL,
    PRIMARY KEY (Id),
    KEY IX_Alerts_Type_ProductId_BatchId (Type, ProductId, BatchId),
    KEY IX_Alerts_ProductId (ProductId),
    KEY IX_Alerts_BatchId (BatchId),
    CONSTRAINT FK_Alerts_Products_ProductId     FOREIGN KEY (ProductId) REFERENCES Products (Id)       ON DELETE CASCADE,
    CONSTRAINT FK_Alerts_ProductBatches_BatchId FOREIGN KEY (BatchId)   REFERENCES ProductBatches (Id) ON DELETE CASCADE
) CHARACTER SET utf8mb4;

-- ----------------------------------------------------------------- audit log
CREATE TABLE IF NOT EXISTS AuditLogs (
    Id         BIGINT NOT NULL AUTO_INCREMENT,
    Timestamp  DATETIME(6) NOT NULL,
    UserId     INT NULL,
    Username   VARCHAR(50) NOT NULL,
    Action     VARCHAR(30) NOT NULL,                 -- Create, Update, Delete, Login, LoginFailed, AccountLocked ...
    EntityName VARCHAR(60) NOT NULL,
    EntityId   VARCHAR(50) NULL,
    OldValues  LONGTEXT    NULL,                     -- JSON
    NewValues  LONGTEXT    NULL,                     -- JSON
    Details    VARCHAR(500) NULL,
    IpAddress  VARCHAR(45)  NULL,
    PRIMARY KEY (Id),
    KEY IX_AuditLogs_Timestamp (Timestamp),
    KEY IX_AuditLogs_EntityName_EntityId (EntityName, EntityId),
    KEY IX_AuditLogs_Username (Username)
) CHARACTER SET utf8mb4;