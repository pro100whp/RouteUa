/* Повністю видаляє БД RouteUa (для перестворення: drop-db.sql → schema.sql → seed.sql).
   SINGLE_USER ... ROLLBACK IMMEDIATE — розриває активні підключення (наприклад, запущеного API). */
IF DB_ID(N'RouteUa') IS NOT NULL
BEGIN
    ALTER DATABASE RouteUa SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE RouteUa;
END
GO
