# Перестворює БД RouteUa однією командою: drop-db.sql → schema.sql → seed.sql → seed-history.sql (історія за 7 днів для звітів).
# Скрипти виконуються sqlcmd усередині контейнера routeua-sqlserver (папка ./database змонтована як /database).
# Запуск з кореня репозиторію:  powershell -ExecutionPolicy Bypass -File database/reset-db.ps1
# Пароль sa не потрібен у команді — sqlcmd бере його зі змінної MSSQL_SA_PASSWORD самого контейнера.

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$container = 'routeua-sqlserver'

$state = docker inspect -f '{{.State.Health.Status}}' $container 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Контейнер $container не знайдено. Запустіть: docker compose up -d" -ForegroundColor Red
    exit 1
}
if ($state -ne 'healthy') {
    Write-Host "SQL Server ще запускається (стан: $state). Спробуйте за хвилину." -ForegroundColor Yellow
    exit 1
}

foreach ($script in 'drop-db.sql', 'schema.sql', 'seed.sql', 'seed-history.sql') {
    Write-Host "→ $script"
    # `$MSSQL_SA_PASSWORD розгортає bash у контейнері, а не PowerShell
    docker exec $container bash -c "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P `"`$MSSQL_SA_PASSWORD`" -C -b -f 65001 -i /database/$script"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Помилка у $script — зупинено." -ForegroundColor Red
        exit 1
    }
}

Write-Host 'Готово: БД перестворено з демо-даними.' -ForegroundColor Green
