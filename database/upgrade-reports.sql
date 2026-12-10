/*
  Етап 10: оновлення наявної БД RouteUa (без втрати даних). Нова БД із schema.sql уже має ці зміни.
  - статус замовлення «На місці» (Arrived) — його пише кнопка кур'єра «На місці»;
  - ціна пального бізнесу (грн/л) — для звіту «Економія».
  Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-reports.sql'
*/
USE RouteUa;
GO

IF NOT EXISTS (SELECT 1 FROM OrderStatuses WHERE Code = N'Arrived')
    INSERT INTO OrderStatuses (Code, Name, IsFinal) VALUES (N'Arrived', N'На місці', 0);

-- Зупинки, які на етапі 7 позначено «На місці» як InDelivery, — переводимо в Arrived (лише записи кур'єра з такою причиною).
UPDATE h SET OrderStatusId = (SELECT Id FROM OrderStatuses WHERE Code = N'Arrived')
FROM OrderStatusHistory h
JOIN OrderStatuses s ON s.Id = h.OrderStatusId
WHERE s.Code = N'InDelivery' AND h.Reason = N'Кур''єр на місці';

IF COL_LENGTH('Businesses', 'FuelPricePerLiter') IS NULL
    ALTER TABLE Businesses ADD FuelPricePerLiter DECIMAL(6,2) NOT NULL
        CONSTRAINT DF_Businesses_FuelPricePerLiter DEFAULT 60;
GO

SELECT Code, Name FROM OrderStatuses ORDER BY Id;
GO
