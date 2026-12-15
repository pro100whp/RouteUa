/*
  Етап 14: автопідтвердження подій з Telegram увімкнене за замовчуванням (поріг 0.8).
  Оновлення наявної БД RouteUa без втрати даних. Нова БД із schema.sql + seed.sql уже має ці зміни.
  Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage14.sql'
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO
USE RouteUa;
GO

/* ------ Значення за замовчуванням для нових бізнесів: AutoConfirmRoadEvents = 1 ------ */
-- Ім'я старого DEFAULT залежить від того, як створено колонку (schema.sql — системне ім'я, upgrade-stage12 — DF_…),
-- тому шукаємо його в sys.default_constraints і видаляємо, а потім додаємо новий з відомим ім'ям.
DECLARE @oldDefault SYSNAME = (
    SELECT dc.name FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('Businesses') AND c.name = 'AutoConfirmRoadEvents');
IF @oldDefault IS NOT NULL
    EXEC(N'ALTER TABLE Businesses DROP CONSTRAINT ' + @oldDefault);
ALTER TABLE Businesses ADD CONSTRAINT DF_Businesses_AutoConfirmRoadEvents DEFAULT 1 FOR AutoConfirmRoadEvents;
GO

/* ------------------- Наявні бізнеси: увімкнути автопідтвердження ------------------- */
UPDATE Businesses SET AutoConfirmRoadEvents = 1 WHERE AutoConfirmRoadEvents = 0;
GO

SELECT Id, Name, AutoConfirmRoadEvents, AutoConfirmMinConfidence FROM Businesses;
GO
