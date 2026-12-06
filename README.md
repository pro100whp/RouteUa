# RouteUA

Планувальник маршрутів доставки для малого бізнесу з власними кур'єрами (курсова робота з ТРПЗ).

## Структура

```
backend/    ASP.NET Core 9 (Clean Architecture): Domain, Application, Infrastructure, Api, Tests
frontend/   React + Vite + TypeScript + Mantine
docker-compose.yml   SQL Server 2022
.env.example         зразок змінних оточення
```

## Що потрібно

- .NET SDK 9
- Node.js 24
- Docker Desktop

## 1. База даних (SQL Server у Docker)

```bash
cp .env.example .env        # і за потреби змініть SQL_SA_PASSWORD
docker compose up -d
docker compose ps           # статус має стати "healthy" (~30 с)
```

Підключення: `localhost,1433`, користувач `sa`, пароль — з `.env`.
Дані зберігаються в томі `sqlserver-data`; повністю видалити БД: `docker compose down -v`.

## 2. Бекенд

```bash
cd backend
dotnet build
dotnet run --project RouteUa.Api --launch-profile http
```

- API: http://localhost:5080
- Swagger: http://localhost:5080/swagger
- Перевірка: http://localhost:5080/api/health → `{"status":"ok"}`

Тести: `dotnet test` (у папці `backend`).

## 3. Фронтенд

```bash
cd frontend
npm install
npm run dev
```

Відкрийте http://localhost:5173 — сторінка покаже стан сервера (відповідь `/api/health`).
Якщо API працює на іншій адресі, скопіюйте `frontend/.env.example` у `frontend/.env` і змініть `VITE_API_URL`.
