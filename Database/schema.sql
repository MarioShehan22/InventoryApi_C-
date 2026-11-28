-- OPTIONAL: the API creates the database and tables automatically on first run (EnsureCreated).
-- Use this script only if you prefer to create the schema manually in MySQL Workbench / mysql CLI.
-- Run it BEFORE starting the API for the first time.

CREATE DATABASE IF NOT EXISTS inventory_api_db CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE inventory_api_db;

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

CREATE TABLE IF NOT EXISTS Products (
    Id              INT NOT NULL AUTO_INCREMENT,
    Sku             VARCHAR(50)  NOT NULL,
    Name            VARCHAR(150) NOT NULL,
    Description     VARCHAR(500) NULL,
    CategoryId      INT NOT NULL,
    SupplierId      INT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL,
    QuantityInStock INT NOT NULL,
    ReorderLevel    INT NOT NULL,
    CreatedAt       DATETIME(6) NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Products_Sku (Sku),
    KEY IX_Products_CategoryId (CategoryId),
    KEY IX_Products_SupplierId (SupplierId),
    CONSTRAINT FK_Products_Categories_CategoryId FOREIGN KEY (CategoryId) REFERENCES Categories (Id) ON DELETE RESTRICT,
    CONSTRAINT FK_Products_Suppliers_SupplierId  FOREIGN KEY (SupplierId) REFERENCES Suppliers (Id)  ON DELETE SET NULL
) CHARACTER SET utf8mb4;

-- Type: 1 = StockIn, 2 = StockOut, 3 = Adjustment
CREATE TABLE IF NOT EXISTS StockTransactions (
    Id        INT NOT NULL AUTO_INCREMENT,
    ProductId INT NOT NULL,
    Type      INT NOT NULL,
    Quantity  INT NOT NULL,
    Note      VARCHAR(300) NULL,
    CreatedAt DATETIME(6) NOT NULL,
    PRIMARY KEY (Id),
    KEY IX_StockTransactions_ProductId (ProductId),
    CONSTRAINT FK_StockTransactions_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE
) CHARACTER SET utf8mb4;

-- Users for JWT login. Passwords are BCrypt hashes (the API seeds 'admin' and 'staff' on first run).
CREATE TABLE IF NOT EXISTS Users (
    Id           INT NOT NULL AUTO_INCREMENT,
    Username     VARCHAR(50)  NOT NULL,
    PasswordHash VARCHAR(100) NOT NULL,
    FullName     VARCHAR(100) NOT NULL,
    Role         VARCHAR(20)  NOT NULL,   -- 'Admin' or 'Staff'
    IsActive     TINYINT(1)   NOT NULL,
    CreatedAt    DATETIME(6)  NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Users_Username (Username)
) CHARACTER SET utf8mb4;
