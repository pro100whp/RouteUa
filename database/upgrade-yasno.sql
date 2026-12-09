/*
  Оновлення наявної БД RouteUa під провайдера відключень YASNO (без втрати даних).
  Нова БД із schema.sql уже має ці зміни — запускати не треба. Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-yasno.sql'
*/
USE RouteUa;
GO

IF COL_LENGTH('Addresses', 'OutagesSource') IS NULL
    ALTER TABLE Addresses ADD OutagesSource NVARCHAR(20) NULL;
IF COL_LENGTH('Addresses', 'OutageGroup') IS NULL
    ALTER TABLE Addresses ADD OutageGroup NVARCHAR(10) NULL;
IF COL_LENGTH('Addresses', 'OutageGroupCheckedAt') IS NULL
    ALTER TABLE Addresses ADD OutageGroupCheckedAt DATETIME2 NULL;
GO

-- Старе обмеження Source (Dtek / Manual / Demo) мало автоматичну назву — знаходимо й замінюємо на іменоване.
DECLARE @name SYSNAME, @sql NVARCHAR(400);
DECLARE checks CURSOR LOCAL FOR
    SELECT cc.name FROM sys.check_constraints cc
    WHERE cc.parent_object_id = OBJECT_ID('OutageSchedules') AND cc.definition LIKE '%Source%';
OPEN checks;
FETCH NEXT FROM checks INTO @name;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'ALTER TABLE OutageSchedules DROP CONSTRAINT ' + QUOTENAME(@name);
    EXEC sp_executesql @sql;
    FETCH NEXT FROM checks INTO @name;
END
CLOSE checks;
DEALLOCATE checks;

ALTER TABLE OutageSchedules ADD CONSTRAINT CK_OutageSchedules_Source
    CHECK (Source IN (N'Yasno', N'OutageDataUa', N'OutageDataUaPreset', N'Dtek', N'Manual', N'Demo'));
GO

PRINT N'Готово: БД оновлено під YASNO.';
