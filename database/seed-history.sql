/* =====================================================================
   RouteUA — історія за останні 7 днів для звітів (етап 10). Запускати ПІСЛЯ seed.sql.
   Можна запускати і на наявній БД: якщо минулі плани вже є — скрипт нічого не робить.
   ---------------------------------------------------------------------
   Для кожного з 7 минулих днів:
   - ~13 замовлень води (частина з вікном 09:00–12:00), історія статусів Нове → Заплановане → На місці → Доставлено / Не вдалося;
   - завершений план (Completed) на 3 кур'єрів (Олег — бус, Тарас — Skoda, Денис — Logan), факт прибуття
     іноді із запізненням, кожне 8-ме замовлення «Не вдалося» (немає вдома / відмова / немає доступу);
   - виплати за тарифом бізнесу (старші за 3 дні — «виплачено»);
   - пояснення алгоритму: «потрібен ліфт» перенесено на час зі світлом; у непарні дні одне замовлення
     не розміщено через світло і перенесено на наступний день; кожен 3-й день — закритий міст Метро й об'їзди.
   Метрики «до/після»: наївний план на 18–30 % довший.
   ===================================================================== */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

USE RouteUa;
GO

DECLARE @businessId INT = (SELECT Id FROM Businesses WHERE Name = N'Чиста вода');
DECLARE @today DATE = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'FLE Standard Time' AS DATE);

IF @businessId IS NULL
BEGIN
    RAISERROR(N'Спершу завантажте seed.sql (бізнес «Чиста вода»).', 16, 1);
    SET NOEXEC ON;
END
ELSE IF EXISTS (SELECT 1 FROM RoutePlans WHERE BusinessId = @businessId AND PlanDate < @today)
BEGIN
    PRINT N'Минулі плани вже є — історію не додаємо.';
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;

DECLARE @businessId   INT  = (SELECT Id FROM Businesses WHERE Name = N'Чиста вода');
DECLARE @today        DATE = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'FLE Standard Time' AS DATE);
DECLARE @dispatcherId INT  = (SELECT Id FROM Users WHERE Login = N'dispatcher');
DECLARE @water19      INT  = (SELECT Id FROM Products WHERE BusinessId = @businessId AND Name = N'Вода питна 19 л');
DECLARE @sNew INT = (SELECT Id FROM OrderStatuses WHERE Code = N'New');
DECLARE @sPlanned INT = (SELECT Id FROM OrderStatuses WHERE Code = N'Planned');
DECLARE @sArrived INT = (SELECT Id FROM OrderStatuses WHERE Code = N'Arrived');
DECLARE @sDelivered INT = (SELECT Id FROM OrderStatuses WHERE Code = N'Delivered');
DECLARE @sFailed INT = (SELECT Id FROM OrderStatuses WHERE Code = N'Failed');
DECLARE @rateKm DECIMAL(10,2), @rateDelivery DECIMAL(10,2), @rateHour DECIMAL(10,2);
SELECT @rateKm = RatePerKm, @rateDelivery = RatePerDelivery, @rateHour = RatePerHour FROM Businesses WHERE Id = @businessId;

-- Кур'єри історії: номер у плані (0..2) і їхня типова машина.
DECLARE @couriers TABLE (Slot INT, CourierId INT, CourierName NVARCHAR(200), VehicleId INT);
INSERT INTO @couriers
SELECT v.Slot, c.Id, c.FullName, c.DefaultVehicleId
FROM (VALUES (0, N'courier1'), (1, N'courier2'), (2, N'courier4')) AS v(Slot, Login)
JOIN Users u ON u.Login = v.Login
JOIN Couriers c ON c.UserId = u.Id;

DECLARE @d INT = 7;
WHILE @d >= 1
BEGIN
    DECLARE @date DATE = DATEADD(DAY, -@d, @today);
    DECLARE @dayStart DATETIME2 = CAST(@date AS DATETIME2);                                   -- київська північ (як у RouteStops)
    DECLARE @utcShift INT = DATEDIFF(MINUTE, CAST(@dayStart AT TIME ZONE 'FLE Standard Time' AT TIME ZONE 'UTC' AS DATETIME2), @dayStart);

    -- 1. План дня (метрики заповнимо в кінці)
    INSERT INTO RoutePlans (BusinessId, PlanDate, Status, CreatedByUserId, CreatedAt)
    VALUES (@businessId, @date, N'Completed', @dispatcherId, DATEADD(HOUR, -6, @dayStart));
    DECLARE @planId INT = SCOPE_IDENTITY();

    -- 2. Нові замовлення дня + позиції + «Нове»
    DECLARE @orders TABLE (OrderId INT);
    DELETE FROM @orders;
    INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Source, CreatedAt)
    OUTPUT inserted.Id INTO @orders
    SELECT @businessId, ca.Id, @date,
           CASE WHEN ca.Id % 4 = 0 THEN CAST('09:00' AS TIME) END,
           CASE WHEN ca.Id % 4 = 0 THEN CAST('12:00' AS TIME) END,
           N'Manual', DATEADD(HOUR, -20, @dayStart)
    FROM CustomerAddresses ca JOIN Customers c ON c.Id = ca.CustomerId
    WHERE c.BusinessId = @businessId AND (ca.Id + @d) % 3 = 0;

    INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice)
    SELECT OrderId, @water19, 1 + OrderId % 2, 120 FROM @orders;
    INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedAt, ChangedByUserId)
    SELECT OrderId, @sNew, DATEADD(HOUR, -20, @dayStart), @dispatcherId FROM @orders;

    -- 3. Непарні дні: найвищий «потрібен ліфт» не розміщено через світло → переносимо на наступний день
    IF @d % 2 = 1
    BEGIN
        DECLARE @postponed INT, @postponedText NVARCHAR(500);
        SELECT TOP 1 @postponed = o.Id,
               @postponedText = N'№' + CAST(o.Id AS NVARCHAR) + N' (' + a.Street + N', ' + a.House + N', ' + CAST(ca.Floor AS NVARCHAR)
                   + N' поверх) не розміщено: за адресою немає світла 08:00–18:00, а потрібен ліфт — запропоновано на '
                   + FORMAT(DATEADD(DAY, 1, @date), 'dd.MM') + N'.'
        FROM Orders o
        JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId
        JOIN Addresses a ON a.Id = ca.AddressId
        WHERE o.BusinessId = @businessId AND o.DeliveryDate = @date AND ca.Floor >= 4 AND a.HasLift = 1
              AND NOT EXISTS (SELECT 1 FROM RouteStops s WHERE s.OrderId = o.Id)
        ORDER BY ca.Floor DESC, o.Id;
        IF @postponed IS NOT NULL
        BEGIN
            UPDATE Orders SET DeliveryDate = DATEADD(DAY, 1, @date) WHERE Id = @postponed;
            INSERT INTO RouteExplanations (RoutePlanId, RouteStopId, Kind, Text, CreatedAt)
            VALUES (@planId, NULL, N'Outage', @postponedText, DATEADD(HOUR, -6, @dayStart));
        END
        SET @postponed = NULL;
    END

    -- 4. Маршрути: 3 кур'єри; замовлення дня ділимо порівну за довготою (захід → схід)
    INSERT INTO Routes (RoutePlanId, CourierId, VehicleId, PlannedStart)
    SELECT @planId, CourierId, VehicleId, DATEADD(MINUTE, 9 * 60, @dayStart) FROM @couriers;

    ;WITH dayOrders AS (
        SELECT o.Id AS OrderId, ca.Floor, a.HasLift, a.Latitude,
               NTILE(3) OVER (ORDER BY a.Longitude, o.Id) - 1 AS Slot
        FROM Orders o
        JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId
        JOIN Addresses a ON a.Id = ca.AddressId
        WHERE o.BusinessId = @businessId AND o.DeliveryDate = @date
              AND NOT EXISTS (SELECT 1 FROM RouteStops s WHERE s.OrderId = o.Id)
    ), sequenced AS (
        SELECT d.*, ROW_NUMBER() OVER (PARTITION BY d.Slot ORDER BY d.Latitude, d.OrderId) AS Seq FROM dayOrders d
    )
    INSERT INTO RouteStops (RouteId, OrderId, Sequence, PlannedArrival, ActualArrival, ServiceMinutes, NeedsLift, NoPowerWarning)
    SELECT r.Id, s.OrderId, s.Seq,
           DATEADD(MINUTE, 9 * 60 + 25 + (s.Seq - 1) * 24, @dayStart),
           -- факт: від 15 хв раніше до 34 хв пізніше плану
           DATEADD(MINUTE, 9 * 60 + 25 + (s.Seq - 1) * 24 + (s.OrderId * 7) % 50 - 15, @dayStart),
           CASE WHEN s.Floor >= 4 AND s.HasLift = 0 THEN 12 ELSE 8 END,
           CASE WHEN s.Floor >= 4 AND s.HasLift = 1 THEN 1 ELSE 0 END,
           CASE WHEN s.OrderId % 11 = 0 AND NOT (s.Floor >= 4 AND s.HasLift = 1) THEN 1 ELSE 0 END
    FROM sequenced s
    JOIN @couriers c ON c.Slot = s.Slot
    JOIN Routes r ON r.RoutePlanId = @planId AND r.CourierId = c.CourierId;

    -- 5. Історія статусів: Заплановане (напередодні), На місці, Доставлено / Не вдалося (кожне 8-ме). Час — UTC.
    INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedAt, ChangedByUserId, Reason)
    SELECT s.OrderId, @sPlanned, DATEADD(HOUR, -6, @dayStart), @dispatcherId, N'Включено в план маршрутів'
    FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId WHERE r.RoutePlanId = @planId;

    INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedAt, ChangedByUserId, Reason)
    SELECT s.OrderId, @sArrived, DATEADD(MINUTE, -@utcShift, s.ActualArrival), c.UserId, N'Кур''єр на місці'
    FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId JOIN Couriers c ON c.Id = r.CourierId WHERE r.RoutePlanId = @planId;

    INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedAt, ChangedByUserId, Reason)
    SELECT s.OrderId,
           CASE WHEN s.OrderId % 8 = 0 THEN @sFailed ELSE @sDelivered END,
           DATEADD(MINUTE, s.ServiceMinutes - @utcShift, s.ActualArrival), c.UserId,
           CASE WHEN s.OrderId % 8 <> 0 THEN NULL
                WHEN s.OrderId % 3 = 0 THEN N'Не вдалося: немає вдома — телефон не відповідає'
                WHEN s.OrderId % 3 = 1 THEN N'Не вдалося: відмова'
                ELSE N'Не вдалося: немає доступу — код домофона не підходить' END
    FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId JOIN Couriers c ON c.Id = r.CourierId WHERE r.RoutePlanId = @planId;

    UPDATE s SET DeliveredLatitude = a.Latitude, DeliveredLongitude = a.Longitude
    FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId JOIN Orders o ON o.Id = s.OrderId
    JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId JOIN Addresses a ON a.Id = ca.AddressId
    WHERE r.RoutePlanId = @planId AND s.OrderId % 8 <> 0;

    -- 6. Маршрути: план і факт (виїзд о 09:00–09:10, повернення через 25 хв після останньої точки), км
    UPDATE r SET
        PlannedEnd  = DATEADD(MINUTE, 25 + x.LastService, x.LastPlanned),
        PlannedKm   = CAST(8 + x.Stops * 3.4 + c.Slot * 2.5 + @d % 3 AS DECIMAL(9,2)),
        ActualStart = DATEADD(MINUTE, 9 * 60 + (@d % 3) * 5, @dayStart),
        ActualEnd   = DATEADD(MINUTE, 25 + x.LastService, x.LastActual),
        ActualKm    = CAST(8 + x.Stops * 3.4 + c.Slot * 2.5 + @d % 3 AS DECIMAL(9,2))
    FROM Routes r
    JOIN @couriers c ON c.CourierId = r.CourierId
    CROSS APPLY (SELECT COUNT(*) AS Stops, MAX(s.PlannedArrival) AS LastPlanned, MAX(s.ActualArrival) AS LastActual,
                        MAX(s.ServiceMinutes) AS LastService
                 FROM RouteStops s WHERE s.RouteId = r.Id) x
    WHERE r.RoutePlanId = @planId;

    -- Маршрут без зупинок (мало замовлень) — прибираємо
    DELETE FROM Routes WHERE RoutePlanId = @planId AND NOT EXISTS (SELECT 1 FROM RouteStops s WHERE s.RouteId = Routes.Id);

    -- 7. Виплати за тарифом бізнесу: км × ставка + доставлені × ставка + години × ставка
    INSERT INTO CourierPayouts (RouteId, Amount, Km, Deliveries, Hours, IsPaid, PaidAt)
    SELECT r.Id,
           CAST(r.ActualKm * @rateKm + x.Delivered * @rateDelivery + x.Hours * @rateHour AS DECIMAL(10,2)),
           r.ActualKm, x.Delivered, x.Hours,
           CASE WHEN @d >= 4 THEN 1 ELSE 0 END,
           CASE WHEN @d >= 4 THEN DATEADD(DAY, 3, @dayStart) END
    FROM Routes r
    CROSS APPLY (SELECT SUM(CASE WHEN s.OrderId % 8 <> 0 THEN 1 ELSE 0 END) AS Delivered,
                        CAST(DATEDIFF(MINUTE, r.ActualStart, r.ActualEnd) / 60.0 AS DECIMAL(5,2)) AS Hours
                 FROM RouteStops s WHERE s.RouteId = r.Id) x
    WHERE r.RoutePlanId = @planId;

    -- 8. Пояснення: підсумок; «потрібен ліфт» перенесено на час зі світлом (перша така зупинка дня)
    INSERT INTO RouteExplanations (RoutePlanId, RouteStopId, Kind, Text, CreatedAt)
    SELECT TOP 1 @planId, s.Id, N'Outage',
           N'№' + CAST(s.OrderId AS NVARCHAR) + N' (' + CAST(ca.Floor AS NVARCHAR) + N' поверх, ' + CAST((1 + s.OrderId % 2) * 20 AS NVARCHAR)
           + N' кг) поставлено на ' + FORMAT(s.PlannedArrival, 'HH:mm') + N': 11:00–14:00 за адресою немає світла, потрібен ліфт — '
           + N'лише час зі світлом (з запасом 15 хв до відключення).',
           DATEADD(HOUR, -6, @dayStart)
    FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId JOIN Orders o ON o.Id = s.OrderId JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId
    WHERE r.RoutePlanId = @planId AND s.NeedsLift = 1
    ORDER BY s.Id;

    -- Кожен 3-й день: міст Метро закрито, у двох кур'єрів — об'їзд
    IF @d % 3 = 0
    BEGIN
        INSERT INTO RouteExplanations (RoutePlanId, RouteStopId, Kind, Text, CreatedAt) VALUES
        (@planId, NULL, N'RoadEvent', N'Враховано підтверджену подію: міст Метро — ремонт покриття, серйозність висока: '
            + N'міст вважається закритим, переїзди через Дніпро йдуть іншими мостами.', DATEADD(HOUR, -6, @dayStart));
        INSERT INTO RouteExplanations (RoutePlanId, RouteStopId, Kind, Text, CreatedAt)
        SELECT @planId, s.Id, N'RoadEvent',
               c.CourierName + N', переїзд до №' + CAST(s.OrderId AS NVARCHAR) + N': міст Метро закрито — об''їзд Південним мостом.',
               DATEADD(HOUR, -6, @dayStart)
        FROM RouteStops s JOIN Routes r ON r.Id = s.RouteId JOIN @couriers c ON c.CourierId = r.CourierId
        WHERE r.RoutePlanId = @planId AND s.Sequence = 2 AND c.Slot IN (0, 1);
    END

    -- 9. Метрики плану «до/після»
    UPDATE p SET
        OptimizedKm      = x.Km,
        NaiveKm          = CAST(x.Km * (1.18 + (@d % 4) * 0.04) AS DECIMAL(9,2)),
        OptimizedMinutes = x.Minutes,
        NaiveMinutes     = CAST(x.Minutes * 1.15 AS INT)
    FROM RoutePlans p
    CROSS APPLY (SELECT SUM(r.PlannedKm) AS Km, SUM(DATEDIFF(MINUTE, r.PlannedStart, r.PlannedEnd)) AS Minutes
                 FROM Routes r WHERE r.RoutePlanId = p.Id) x
    WHERE p.Id = @planId;

    INSERT INTO RouteExplanations (RoutePlanId, RouteStopId, Kind, Text, CreatedAt)
    SELECT @planId, NULL, N'Summary',
           N'Оптимізований план: ' + FORMAT(OptimizedKm, '0.#') + N' км проти ' + FORMAT(NaiveKm, '0.#') + N' км у наївному.',
           DATEADD(HOUR, -6, @dayStart)
    FROM RoutePlans WHERE Id = @planId;

    SET @d = @d - 1;
END

-- Вчорашня невдала доставка була вже третьою спробою → на «Плануванні» вона в блоці «Потребує уваги диспетчера».
-- Дві попередні спроби — замовлення того самого клієнта в минулі дні (теж робимо їх «Не вдалося» і знімаємо з виплати).
DECLARE @chain TABLE (Number INT, OrderId INT);
DECLARE @lastId INT = (SELECT TOP 1 o.Id FROM Orders o
                       JOIN vw_OrderCurrentStatus s ON s.OrderId = o.Id
                       WHERE o.BusinessId = @businessId AND s.StatusCode = N'Failed' AND o.DeliveryDate = DATEADD(DAY, -1, @today)
                       ORDER BY o.Id);
INSERT INTO @chain
SELECT 3 - ROW_NUMBER() OVER (ORDER BY o.DeliveryDate DESC, o.Id DESC), o.Id
FROM Orders o JOIN Orders last ON last.Id = @lastId
WHERE o.CustomerAddressId = last.CustomerAddressId AND o.DeliveryDate <= last.DeliveryDate
  AND EXISTS (SELECT 1 FROM RouteStops s WHERE s.OrderId = o.Id);
DELETE FROM @chain WHERE Number < 0;

UPDATE cp SET Deliveries = cp.Deliveries - 1, Amount = cp.Amount - @rateDelivery
FROM CourierPayouts cp JOIN RouteStops s ON s.RouteId = cp.RouteId JOIN @chain ch ON ch.OrderId = s.OrderId
JOIN vw_OrderCurrentStatus cs ON cs.OrderId = s.OrderId
WHERE cs.StatusCode = N'Delivered';

UPDATE s SET DeliveredLatitude = NULL, DeliveredLongitude = NULL
FROM RouteStops s JOIN @chain ch ON ch.OrderId = s.OrderId;

UPDATE h SET OrderStatusId = @sFailed, Reason = CASE ch.Number WHEN 0 THEN N'Не вдалося: немає вдома — телефон не відповідає'
                                                               ELSE N'Не вдалося: немає доступу — код домофона не підходить' END
FROM OrderStatusHistory h JOIN @chain ch ON ch.OrderId = h.OrderId
WHERE h.OrderStatusId = @sDelivered;

UPDATE o SET RetryNumber = ch.Number, RetryOfOrderId = previous.OrderId,
       Source = CASE WHEN ch.Number > 0 THEN N'Retry' ELSE o.Source END,
       Comment = CASE WHEN ch.Number > 0 THEN N'Повторна спроба ' + CAST(ch.Number AS NVARCHAR) + N' з 2 — №' + CAST(previous.OrderId AS NVARCHAR) ELSE o.Comment END
FROM Orders o JOIN @chain ch ON ch.OrderId = o.Id LEFT JOIN @chain previous ON previous.Number = ch.Number - 1;

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO

SELECT p.PlanDate, p.Status, p.NaiveKm, p.OptimizedKm,
       (SELECT COUNT(*) FROM Routes r WHERE r.RoutePlanId = p.Id) AS Routes,
       (SELECT COUNT(*) FROM Routes r JOIN RouteStops s ON s.RouteId = r.Id WHERE r.RoutePlanId = p.Id) AS Stops,
       (SELECT SUM(cp.Amount) FROM Routes r JOIN CourierPayouts cp ON cp.RouteId = r.Id WHERE r.RoutePlanId = p.Id) AS Payouts
FROM RoutePlans p
WHERE p.PlanDate < CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'FLE Standard Time' AS DATE)
ORDER BY p.PlanDate;
GO
