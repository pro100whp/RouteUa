/*
  Етап 12: оновлення наявної БД RouteUa (без втрати даних). Нова БД із schema.sql уже має ці зміни.
  Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage12.sql'
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
USE RouteUa;
GO

/* ------------------- Маршрути: очікування, кілька рейсів -------------------- */
IF COL_LENGTH('RouteStops', 'WaitMinutes') IS NULL
    ALTER TABLE RouteStops ADD WaitMinutes INT NOT NULL CONSTRAINT DF_RouteStops_WaitMinutes DEFAULT 0;
IF COL_LENGTH('RouteStops', 'ReloadBefore') IS NULL
    ALTER TABLE RouteStops ADD ReloadBefore BIT NOT NULL CONSTRAINT DF_RouteStops_ReloadBefore DEFAULT 0;
-- Пояснення до нерозміщених замовлень: зупинки в плані немає, тож посилаємось на саме замовлення.
IF COL_LENGTH('RouteExplanations', 'OrderId') IS NULL
    ALTER TABLE RouteExplanations ADD OrderId INT NULL CONSTRAINT FK_RouteExplanations_Order REFERENCES Orders(Id);
GO

/* ---------------------- Рівномірність: повзунок, метрики ---------------------- */
IF COL_LENGTH('RouteExplanations', 'CourierId') IS NULL
    ALTER TABLE RouteExplanations ADD CourierId INT NULL CONSTRAINT FK_RouteExplanations_Courier REFERENCES Couriers(Id);
IF COL_LENGTH('RoutePlans', 'EconomyKm') IS NULL
    ALTER TABLE RoutePlans ADD EconomyKm DECIMAL(9,2) NULL, EconomySpreadPercent INT NULL;
IF COL_LENGTH('RoutePlans', 'SpreadReason') IS NULL
    ALTER TABLE RoutePlans ADD SpreadReason NVARCHAR(300) NULL;
IF COL_LENGTH('Businesses', 'BalancePriority') IS NULL
    ALTER TABLE Businesses ADD BalancePriority INT NOT NULL
        CONSTRAINT DF_Businesses_BalancePriority DEFAULT 75
        CONSTRAINT CK_Businesses_BalancePriority CHECK (BalancePriority BETWEEN 0 AND 100);
GO
-- Старий перемикач BalanceMode (Economy / Balanced) замінено повзунком: «Економія» → 0.
IF COL_LENGTH('Businesses', 'BalanceMode') IS NOT NULL
BEGIN
    EXEC (N'UPDATE Businesses SET BalancePriority = 0 WHERE BalanceMode = N''Economy''');
    DECLARE @sql NVARCHAR(MAX) = N'';
    SELECT @sql += N'ALTER TABLE Businesses DROP CONSTRAINT [' + name + N'];' FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'Businesses') AND definition LIKE N'%BalanceMode%';
    SELECT @sql += N'ALTER TABLE Businesses DROP CONSTRAINT [' + d.name + N'];' FROM sys.default_constraints d
        JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
        WHERE d.parent_object_id = OBJECT_ID(N'Businesses') AND c.name = N'BalanceMode';
    EXEC (@sql);
    EXEC (N'ALTER TABLE Businesses DROP COLUMN BalanceMode');
END
GO

/* ----------------------- Ручні рішення диспетчера ----------------------- */
IF COL_LENGTH('Orders', 'IgnoreLightRule') IS NULL
    ALTER TABLE Orders ADD
        IgnoreLightRule BIT NOT NULL CONSTRAINT DF_Orders_IgnoreLightRule DEFAULT 0,
        ForcedCourierId INT NULL CONSTRAINT FK_Orders_ForcedCourier REFERENCES Couriers(Id),
        ExcludedFromPlan BIT NOT NULL CONSTRAINT DF_Orders_ExcludedFromPlan DEFAULT 0;
IF COL_LENGTH('RouteStops', 'ManualNote') IS NULL
    ALTER TABLE RouteStops ADD ManualNote NVARCHAR(300) NULL;
IF COL_LENGTH('RoutePlans', 'UndoSnapshot') IS NULL
    ALTER TABLE RoutePlans ADD
        ManualKm DECIMAL(9,2) NOT NULL CONSTRAINT DF_RoutePlans_ManualKm DEFAULT 0,
        UndoSnapshot NVARCHAR(MAX) NULL;
GO

/* ------------------------ Кур'єр вибув: причина ------------------------ */
IF COL_LENGTH('CourierShifts', 'DropReason') IS NULL
    ALTER TABLE CourierShifts ADD DropReason NVARCHAR(200) NULL;
GO

/* ------------------ Автопідтвердження подій з Telegram ------------------ */
IF COL_LENGTH('Businesses', 'AutoConfirmRoadEvents') IS NULL
    ALTER TABLE Businesses ADD
        AutoConfirmRoadEvents BIT NOT NULL CONSTRAINT DF_Businesses_AutoConfirmRoadEvents DEFAULT 0,
        AutoConfirmMinConfidence DECIMAL(3,2) NOT NULL CONSTRAINT DF_Businesses_AutoConfirmMinConfidence DEFAULT 0.8
            CONSTRAINT CK_Businesses_AutoConfirmMinConfidence CHECK (AutoConfirmMinConfidence BETWEEN 0 AND 1);
IF COL_LENGTH('RoadEvents', 'AutoConfirmed') IS NULL
    ALTER TABLE RoadEvents ADD AutoConfirmed BIT NOT NULL CONSTRAINT DF_RoadEvents_AutoConfirmed DEFAULT 0;
GO

/* ------------- Графіки світла: стан перевірки за будинком і датою ------------- */
IF OBJECT_ID('OutageChecks') IS NULL
    CREATE TABLE OutageChecks (
        AddressId   INT NOT NULL REFERENCES Addresses(Id),
        OutageDate  DATE NOT NULL,
        CheckedAt   DATETIME2 NOT NULL,
        Source      NVARCHAR(20) NULL,
        Error       NVARCHAR(300) NULL,
        CONSTRAINT PK_OutageChecks PRIMARY KEY (AddressId, OutageDate)
    );
GO
-- Старі поля в Addresses не знали, на яку дату перевіряли. Це лише кеш: графіки оновляться самі.
IF COL_LENGTH('Addresses', 'OutagesCheckedAt') IS NOT NULL
    ALTER TABLE Addresses DROP COLUMN OutagesCheckedAt, OutagesCheckError, OutagesSource;
GO

/* ------------- Надбавка кур'єру за підйом пішки (ліфт без світла) ------------- */
IF COL_LENGTH('Businesses', 'RatePerFloorOnFoot') IS NULL
    ALTER TABLE Businesses ADD RatePerFloorOnFoot DECIMAL(10,2) NOT NULL CONSTRAINT DF_Businesses_RatePerFloorOnFoot DEFAULT 0;
IF COL_LENGTH('CourierPayouts', 'FloorsOnFoot') IS NULL
    ALTER TABLE CourierPayouts ADD FloorsOnFoot INT NOT NULL CONSTRAINT DF_CourierPayouts_FloorsOnFoot DEFAULT 0;
GO
CREATE OR ALTER VIEW vw_CourierPayouts AS
SELECT c.BusinessId, c.Id AS CourierId, c.FullName AS CourierName,
       rp.PlanDate, cp.Km, cp.Deliveries, cp.Hours, cp.FloorsOnFoot, cp.Amount, cp.IsPaid, cp.PaidAt
FROM CourierPayouts cp
JOIN Routes r      ON r.Id = cp.RouteId
JOIN RoutePlans rp ON rp.Id = r.RoutePlanId
JOIN Couriers c    ON c.Id = r.CourierId;
GO

/* ------------- Нотатка диспетчера про невдалу доставку ------------- */
IF COL_LENGTH('Orders', 'DispatcherNote') IS NULL
    ALTER TABLE Orders ADD DispatcherNote NVARCHAR(500) NULL;
GO

/* ------------- Назви статусів — однакові всюди (таблиці, карта, звіти) ------------- */
UPDATE OrderStatuses SET Name = N'Заплановано' WHERE Code = N'Planned';
UPDATE OrderStatuses SET Name = N'Скасовано' WHERE Code = N'Cancelled';
UPDATE OrderStatuses SET Name = N'Кур''єр на місці' WHERE Code = N'Arrived';
GO
