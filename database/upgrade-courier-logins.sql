/*
  Етап 7: логіни кур'єрів у наявній БД RouteUa → courier1..courier4 (пароль не змінюється: Demo123!).
  Нова БД із seed.sql уже має ці логіни — запускати не треба. Скрипт можна запускати повторно.

  docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-courier-logins.sql'
*/
USE RouteUa;
GO

UPDATE u SET Login = v.NewLogin
FROM Users u
JOIN (VALUES (N'oleh', N'courier1'), (N'taras', N'courier2'), (N'mykola', N'courier3'), (N'denys', N'courier4'))
     AS v(OldLogin, NewLogin) ON v.OldLogin = u.Login
WHERE NOT EXISTS (SELECT 1 FROM Users x WHERE x.Login = v.NewLogin);

SELECT u.Login, u.FullName FROM Users u JOIN Roles r ON r.Id = u.RoleId WHERE r.Code = N'Courier' ORDER BY u.Login;
GO
