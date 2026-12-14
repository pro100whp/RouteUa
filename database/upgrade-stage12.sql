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
