# RouteUA

Планувальник маршрутів доставки для малого бізнесу з власними кур'єрами (курсова робота з ТРПЗ).
Система розподіляє замовлення дня між кур'єрами з урахуванням вікон доставки, місткості транспорту, графіків
відключень світла (ліфт) і дорожніх подій на мостах Києва, пояснює свої рішення і дає кур'єрам мобільний застосунок (PWA).

## Стек

- Бекенд: ASP.NET Core 9, Clean Architecture (Domain, Application, Infrastructure, Api), EF Core (Database First), xUnit
- БД: SQL Server 2022 у Docker
- Фронтенд: React, Vite, TypeScript, Mantine, Leaflet, TanStack Query
- Інтеграції: OSRM, Nominatim, YASNO, Groq, Telegram

Потрібні .NET SDK 9, Node.js 24, Docker Desktop.

## Запуск

### 1. База даних

```bash
cp .env.example .env        # задайте SQL_SA_PASSWORD і JWT_SECRET
docker compose up -d        # дочекайтеся стану "healthy" (~30 с)
```

Створити БД з нуля з демо-даними (PowerShell, з кореня репозиторію):

```powershell
powershell -ExecutionPolicy Bypass -File database/reset-db.ps1
```

Скрипт виконує `drop-db.sql` → `schema.sql` → `seed.sql` → `seed-history.sql`. Замовлення в демо-даних прив'язані
до дати запуску, тож для свіжого демо просто запустіть його ще раз.

### 2. Бекенд

```bash
cd backend
dotnet run --project RouteUa.Api --launch-profile http
```

API — http://localhost:5080, Swagger — http://localhost:5080/swagger. Тести: `dotnet test` у папці `backend`.

### 3. Фронтенд

```bash
cd frontend
npm install
npm run dev
```

Відкрийте http://localhost:5173. Інша адреса API — `VITE_API_URL` у `frontend/.env` (див. `frontend/.env.example`).
Офлайн-режим застосунку кур'єра працює лише у збірці: `npm run build && npm run preview`.

## Демо-логіни

Пароль у всіх — `Demo123!`.

| Логін | Роль |
|---|---|
| `owner` | власник бізнесу |
| `dispatcher` | диспетчер |
| `courier1` … `courier4` | кур'єри (вхід — `/courier/login`) |
| `admin` | адміністратор платформи |

Кнопки швидкого входу є в режимі розробки або з `DEMO_MODE=true` у `.env`.
Необов'язкові змінні (Groq, Telegram-бот, джерело графіків відключень) описано в `.env.example`.
