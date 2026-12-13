/*
  Етап 11: оновлення наявної БД RouteUa (без втрати даних). Нова БД із schema.sql уже має ці зміни.
  - регулярні замовлення: таблиці RecurringOrders + RecurringOrderItems (заголовок + рядки);
  - замовлення: джерела Recurring / Retry, токен для сторінки клієнта (/t/{токен}),
    повторна спроба (RetryOfOrderId, RetryNumber), посилання на регулярне замовлення (RecurringOrderId);
  - клієнти: прив'язка до Telegram-бота (TelegramChatId, TelegramLinkCode);
  - зупинки: коли клієнту надіслали сповіщення (NotifiedAt);
  - уявлення vw_OrderDetails: + Source, RetryNumber.
  Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage11.sql'
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
USE RouteUa;
GO

/* --------------------------- Регулярні замовлення --------------------------- */
IF OBJECT_ID(N'RecurringOrders') IS NULL
    CREATE TABLE RecurringOrders (
        Id                  INT IDENTITY PRIMARY KEY,
        BusinessId          INT NOT NULL REFERENCES Businesses(Id),
        CustomerAddressId   INT NOT NULL REFERENCES CustomerAddresses(Id),
        Frequency           NVARCHAR(20) NOT NULL CHECK (Frequency IN (N'Weekly', N'EveryNDays', N'WeekDays')),
        IntervalDays        INT NULL CHECK (IntervalDays BETWEEN 1 AND 365),
        WeekDays            NVARCHAR(20) NULL,
        StartDate           DATE NOT NULL,
        WindowFrom          TIME NULL,
        WindowTo            TIME NULL,
        Comment             NVARCHAR(500) NULL,
        IsActive            BIT NOT NULL,
        LastGeneratedDate   DATE NULL,
        CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_RecurringOrders_Window CHECK (WindowFrom IS NULL OR WindowTo IS NULL OR WindowFrom < WindowTo)
    );

IF OBJECT_ID(N'RecurringOrderItems') IS NULL
    CREATE TABLE RecurringOrderItems (
        Id                  INT IDENTITY PRIMARY KEY,
        RecurringOrderId    INT NOT NULL REFERENCES RecurringOrders(Id) ON DELETE CASCADE,
        ProductId           INT NOT NULL REFERENCES Products(Id),
        Quantity            INT NOT NULL CHECK (Quantity > 0),
        CONSTRAINT UQ_RecurringOrderItems UNIQUE (RecurringOrderId, ProductId)
    );

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RecurringOrders_Business')
    CREATE INDEX IX_RecurringOrders_Business ON RecurringOrders(BusinessId);
GO

/* --------------------------------- Orders ---------------------------------- */
-- CHECK для Source у старій схемі без імені — знаходимо його за визначенням і замінюємо на іменований.
DECLARE @oldCheck SYSNAME = (SELECT TOP 1 cc.name FROM sys.check_constraints cc
                             WHERE cc.parent_object_id = OBJECT_ID(N'Orders') AND cc.definition LIKE N'%Source%'
                               AND cc.name <> N'CK_Orders_Source');
IF @oldCheck IS NOT NULL EXEC (N'ALTER TABLE Orders DROP CONSTRAINT [' + @oldCheck + N']');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Orders_Source')
    ALTER TABLE Orders ADD CONSTRAINT CK_Orders_Source
        CHECK (Source IN (N'Manual', N'Import', N'Api', N'Recurring', N'Retry'));

IF COL_LENGTH('Orders', 'TrackingToken') IS NULL
    ALTER TABLE Orders ADD TrackingToken NVARCHAR(40) NULL;
IF COL_LENGTH('Orders', 'RetryOfOrderId') IS NULL
    ALTER TABLE Orders ADD RetryOfOrderId INT NULL CONSTRAINT FK_Orders_RetryOf REFERENCES Orders(Id);
IF COL_LENGTH('Orders', 'RetryNumber') IS NULL
    ALTER TABLE Orders ADD RetryNumber INT NOT NULL CONSTRAINT DF_Orders_RetryNumber DEFAULT 0;
IF COL_LENGTH('Orders', 'RecurringOrderId') IS NULL
    ALTER TABLE Orders ADD RecurringOrderId INT NULL CONSTRAINT FK_Orders_Recurring REFERENCES RecurringOrders(Id);
GO

-- Токени для наявних замовлень, далі — NOT NULL і значення за замовчуванням для нових.
UPDATE Orders SET TrackingToken = LOWER(REPLACE(CONVERT(NVARCHAR(36), NEWID()), N'-', N'')) WHERE TrackingToken IS NULL;
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'Orders') AND name = N'TrackingToken' AND is_nullable = 1)
    ALTER TABLE Orders ALTER COLUMN TrackingToken NVARCHAR(40) NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Orders_TrackingToken')
    ALTER TABLE Orders ADD CONSTRAINT DF_Orders_TrackingToken
        DEFAULT LOWER(REPLACE(CONVERT(NVARCHAR(36), NEWID()), N'-', N'')) FOR TrackingToken;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Orders_TrackingToken')
    CREATE UNIQUE INDEX UX_Orders_TrackingToken ON Orders(TrackingToken);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Orders_RetryOf')
    CREATE UNIQUE INDEX UX_Orders_RetryOf ON Orders(RetryOfOrderId) WHERE RetryOfOrderId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Orders_Recurring_Date')
    CREATE UNIQUE INDEX UX_Orders_Recurring_Date ON Orders(RecurringOrderId, DeliveryDate) WHERE RecurringOrderId IS NOT NULL;
GO

/* ------------------------------ Клієнти, зупинки ---------------------------- */
IF COL_LENGTH('Customers', 'TelegramChatId') IS NULL
    ALTER TABLE Customers ADD TelegramChatId BIGINT NULL;
IF COL_LENGTH('Customers', 'TelegramLinkCode') IS NULL
    ALTER TABLE Customers ADD TelegramLinkCode NVARCHAR(20) NULL;
IF COL_LENGTH('RouteStops', 'NotifiedAt') IS NULL
    ALTER TABLE RouteStops ADD NotifiedAt DATETIME2 NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Customers_TelegramLinkCode')
    CREATE UNIQUE INDEX UX_Customers_TelegramLinkCode ON Customers(TelegramLinkCode) WHERE TelegramLinkCode IS NOT NULL;
GO

/* ------------------------------- vw_OrderDetails ---------------------------- */
CREATE OR ALTER VIEW vw_OrderDetails AS
SELECT o.Id AS OrderId, o.BusinessId, o.DeliveryDate, o.WindowFrom, o.WindowTo, o.Source, o.RetryNumber,
       c.FullName AS CustomerName, c.Phone AS CustomerPhone,
       a.Street, a.House, ca.Apartment, ca.Floor, a.HasLift, a.RiverBank,
       a.Latitude, a.Longitude,
       SUM(oi.Quantity * p.UnitWeightKg) AS TotalWeightKg,
       SUM(oi.Quantity)                  AS TotalItems,
       SUM(oi.Quantity * oi.UnitPrice)   AS TotalPrice,
       cs.StatusCode, cs.StatusName
FROM Orders o
JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId
JOIN Customers c          ON c.Id = ca.CustomerId
JOIN Addresses a          ON a.Id = ca.AddressId
JOIN OrderItems oi        ON oi.OrderId = o.Id
JOIN Products p           ON p.Id = oi.ProductId
LEFT JOIN vw_OrderCurrentStatus cs ON cs.OrderId = o.Id
GROUP BY o.Id, o.BusinessId, o.DeliveryDate, o.WindowFrom, o.WindowTo, o.Source, o.RetryNumber,
         c.FullName, c.Phone, a.Street, a.House, ca.Apartment, ca.Floor, a.HasLift,
         a.RiverBank, a.Latitude, a.Longitude, cs.StatusCode, cs.StatusName;
GO

SELECT (SELECT COUNT(*) FROM RecurringOrders) AS RecurringOrders,
       (SELECT COUNT(*) FROM Orders WHERE TrackingToken IS NOT NULL) AS OrdersWithToken;
GO
