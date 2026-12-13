-- Run this script in SQL Server (SSMS / Azure Data Studio) before starting the API.
IF DB_ID('ShopDb') IS NULL CREATE DATABASE ShopDb;
GO
USE ShopDb;
GO

IF OBJECT_ID('dbo.OrderItems') IS NOT NULL DROP TABLE dbo.OrderItems;
IF OBJECT_ID('dbo.Orders')     IS NOT NULL DROP TABLE dbo.Orders;
IF OBJECT_ID('dbo.Products')   IS NOT NULL DROP TABLE dbo.Products;
GO

CREATE TABLE dbo.Products (
    ProductId   INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100)  NOT NULL,
    Category    NVARCHAR(50)   NOT NULL,
    Price       DECIMAL(10,2)  NOT NULL CHECK (Price >= 0),
    Stock       INT            NOT NULL CHECK (Stock >= 0),
    CreatedAt   DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Orders (
    OrderId       INT IDENTITY(1,1) PRIMARY KEY,
    CustomerName  NVARCHAR(100) NOT NULL,
    OrderDate     DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    TotalAmount   DECIMAL(12,2) NOT NULL
);

CREATE TABLE dbo.OrderItems (
    OrderItemId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId     INT NOT NULL REFERENCES dbo.Orders(OrderId),
    ProductId   INT NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity    INT NOT NULL CHECK (Quantity > 0),
    UnitPrice   DECIMAL(10,2) NOT NULL
);
GO

INSERT INTO dbo.Products (Name, Category, Price, Stock) VALUES
('Wireless Mouse',      'Accessories', 799.00,  50),
('Mechanical Keyboard', 'Accessories', 3499.00, 25),
('27" Monitor',         'Displays',    14999.00, 10),
('USB-C Hub',           'Accessories', 1899.00, 40),
('Laptop Stand',        'Furniture',   1299.00, 30);
GO
