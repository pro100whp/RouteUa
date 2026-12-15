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

### Створити БД і завантажити демо-дані

Одна команда (PowerShell, з кореня репозиторію) — видаляє БД і створює заново з демо-даними:

```powershell
powershell -ExecutionPolicy Bypass -File database/reset-db.ps1
```

Те саме вручну:

Папка `database/` змонтована в контейнер як `/database`, тож скрипти запускаються через `sqlcmd` усередині нього
(команди однакові для PowerShell і Git Bash):

```bash
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/schema.sql'
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/seed.sql'
```

- `schema.sql` — таблиці, індекси, уявлення, початкові довідники; `seed.sql` — демо «Чиста вода» (замовлення на сьогодні й завтра);
  `seed-history.sql` — завершені маршрути за минулі 7 днів (для звітів).
- `-f 65001` — читати файл як UTF-8 (інакше зіпсується український текст).
- Перестворити з нуля: спершу те саме з `/database/drop-db.sql`, потім `schema.sql` і `seed.sql`.
  Замовлення в seed прив'язані до дати запуску, тож для свіжого демо просто перестворіть БД.

Демо-користувачі (пароль у всіх `Demo123!`): `owner` — власник, `dispatcher` — диспетчер, `courier1`…`courier4` — кур'єри, `admin` — адміністратор платформи (без бізнесу).

Входи окремі, сесії не заважають одна одній: офіс — `/login`, кур'єр — `/courier/login` (можна в сусідніх вкладках одного браузера). Кнопки швидкого входу видно в режимі розробки або з `DEMO_MODE=true` у `.env`.

### Оновити сутності після зміни schema.sql (Database First)

```bash
cd backend
dotnet tool restore
dotnet ef dbcontext scaffold "Server=localhost,1433;Database=RouteUa;User Id=sa;Password=<пароль з .env>;TrustServerCertificate=True" Microsoft.EntityFrameworkCore.SqlServer --project RouteUa.Infrastructure --output-dir ../RouteUa.Domain/Entities --namespace RouteUa.Domain.Entities --context-dir Persistence --context AppDbContext --context-namespace RouteUa.Infrastructure.Persistence --no-onconfiguring --force
```

`--no-onconfiguring` обов'язковий: без нього EF вписує рядок з'єднання з паролем прямо в `AppDbContext.cs`.
Після scaffold додайте нові таблиці в `IAppDbContext` (Application/Interfaces).

## 2. Бекенд

```bash
cd backend
dotnet build
dotnet run --project RouteUa.Api --launch-profile http
```

- API: http://localhost:5080
- Swagger: http://localhost:5080/swagger
- Перевірка: http://localhost:5080/api/health → `{"status":"ok"}`
- Перевірка БД: http://localhost:5080/api/health/db → `{"status":"ok","ordersCount":42,...}` (503, якщо БД недоступна)

Рядок з'єднання — в `RouteUa.Api/appsettings.json` (без пароля); пароль API бере з `SQL_SA_PASSWORD` у кореневому `.env`.
Для входу потрібен `JWT_SECRET` (мінімум 32 символи) у тому ж `.env`.

Авторизація у Swagger: виконайте `POST /api/auth/login`, скопіюйте `token`, натисніть **Authorize** і вставте його.

Тести: `dotnet test` (у папці `backend`).

## 3. Фронтенд

```bash
cd frontend
npm install
npm run dev
```

Відкрийте http://localhost:5173 — сторінка покаже стан сервера (відповідь `/api/health`).
Якщо API працює на іншій адресі, скопіюйте `frontend/.env.example` у `frontend/.env` і змініть `VITE_API_URL`.

Вхід: `owner` (власник — бачить усе, зокрема «Кур'єри», «Транспорт», «Товари»), `dispatcher` (замовлення, імпорт, клієнти, адреси),
`admin`, кур'єри `courier1`, `courier2`, `courier3`, `courier4`. Пароль для всіх — `Demo123!`.

## Планування маршрутів

Сторінка «Планування» (диспетчер, власник): дата → «Сформувати маршрути» → маршрути, карта, шкала дня, «Чому так», економія →
правки (перетягнути зупинку на картці чи шкалі, меню «⋯», «Скасувати останню дію») → «Відправити кур'єрам».
Що важливіше — порівну навантажити кур'єрів чи менше км — задає повзунок у «Налаштуваннях».

- `POST /api/planning/{дата}/build` — сформувати маршрути (повторний виклик замінює чернетку), `GET /api/planning/{дата}` — план,
  `POST /api/planning/{дата}/orders/{id}/place` — ручна правка, `POST /api/planning/{дата}/dispatch` — відправити кур'єрам.
- Відстані — OSRM (`Routing:OsrmUrl` або `OSRM_BASE_URL` у `.env`); якщо сервер недоступний — по прямій ×1,3.
- Демо-дані містять закритий міст Метро, ДТП на Дарницькому мосту і графіки відключень світла — щоб на сьогоднішніх
  замовленнях було видно пояснення алгоритму. Дати прив'язані до дня запуску seed, тож для свіжого демо перестворіть БД.

## Застосунок кур'єра (PWA)

Диспетчер: «Планування» → «Сформувати маршрути» → «Відправити кур'єрам». Кур'єр (`courier1`…`courier4`, пароль `Demo123!`)
бачить маршрут на сьогодні: картки зупинок, «Їхати» (Google Maps / Waze), «Подзвонити», «На місці» / «Доставлено» / «Не вдалося»,
нотатки до адрес, міні-карту, після останньої зупинки — «Маршрут завершено» з км, часом і сумою виплати.
Диспетчер на «Сьогодні» і «Плануванні» бачить статуси зупинок і кур'єрів на карті («5 хв тому»).

- API: `GET /api/courier/today`, `POST /api/courier/stops/{id}/arrived|delivered|failed`, `POST /api/courier/addresses/{id}/notes`,
  `POST /api/courier/location`.
- Наявна БД зі старими логінами (`oleh`…) — один раз запустіть `database/upgrade-courier-logins.sql` (так само, як `schema.sql`).
- Офлайн-режим і встановлення працюють лише у збірці (service worker): `cd frontend && npm run build && npm run preview` → http://localhost:4173.
  Без інтернету застосунок відкривається з останнім маршрутом, статуси стають у чергу («⏳ очікує відправки»).

**Перевірити з телефона (Android, Chrome).** Service worker і геолокація працюють лише на `https` або `localhost`,
тому найпростіше — переадресація портів по USB:

1. Запустіть бекенд (`dotnet run ... --launch-profile http`) і `npm run build && npm run preview` у `frontend`.
2. На телефоні ввімкніть «Налагодження USB», підключіть кабелем; на ПК відкрийте `chrome://inspect/#devices` →
   **Port forwarding**: `4173` → `localhost:4173` і `5080` → `localhost:5080`, позначте «Enable port forwarding».
3. На телефоні в Chrome відкрийте http://localhost:4173, увійдіть як `courier1`, меню ⋮ → «Додати на головний екран».
4. Від'єднайте кабель (переадресація йде через USB, тож режим польоту не допоможе) → закрийте й відкрийте застосунок:
   маршрут на місці, «Доставлено» дає «⏳ очікує відправки»; підключіть кабель знову — статус піде на сервер,
   і диспетчер побачить його на «Сьогодні».

Без кабелю (Wi-Fi): бекенд з `--urls http://0.0.0.0:5080`, у `frontend/.env` — `VITE_API_URL=http://<IP-ПК>:5080`,
`npm run build && npx vite preview --host`, IP-адресу фронта (`http://<IP-ПК>:4173`) додайте в `Cors:AllowedOrigins`.
Список і статуси працюватимуть, але офлайн-режим і геолокація — ні (http не на localhost); для них —
`chrome://flags/#unsafely-treat-insecure-origin-as-secure` на телефоні з цією адресою.

**Іконки.** Вкладка браузера — `frontend/public/favicon.svg`. PNG для PWA, `apple-touch-icon` і `favicon.ico` генеруються
з `frontend/public/pwa-icon.svg`: `cd frontend && npx pwa-assets-generator` (налаштування — `pwa-assets.config.ts`).

## Звіти, виплати, експорт

Меню «Звіти» (власник і диспетчер): період (сьогодні / тиждень / місяць / свій), кур'єр, статус; вкладки
«Доставки» (доставлено / не вдалося з причинами, вчасно / із запізненням), «Кур'єри» (км, години, доставки, виплата, % зміни),
«Економія» (наївний vs оптимізований маршрут: км, години, пальне в ₴ — ціна пального в «Налаштуваннях»),
«Вплив світла і доріг». Кожен звіт — таблиця, графік, кнопки **Excel** і **PDF**.
«Виплати кур'єрам» — нарахування за період і разом по кур'єру; позначку «виплачено» ставить лише власник.
«Планування» → розгорнути маршрут → «Маршрутний лист (PDF)»: зупинки по порядку, позначки ліфт / світло, QR-код маршруту в Google Maps.

- API: `GET /api/reports/{deliveries|couriers|savings|impact|payouts}?from=&to=&courierId=&status=`,
  `GET /api/reports/{kind}/export?format=xlsx|pdf&...`, `PUT /api/reports/payouts/{id}/paid`, `GET /api/planning/routes/{id}/sheet`.
- «Вчасно»: прибуття не пізніше кінця вікна; без вікна — не пізніше за план + 30 хв.
- Наявна БД — один раз `database/upgrade-reports.sql` (статус «На місці», ціна пального), а для демо-історії за 7 днів —
  `database/seed-history.sql` (так само, як `schema.sql`; повторний запуск нічого не дублює). `reset-db.ps1` запускає його сам.

## Відключення світла (YASNO)

Сторінка «Відключення світла» → «Оновити з YASNO». Джерело — `OUTAGE_PROVIDER` у `.env` (за замовчуванням `Yasno`):

- для кожної адреси YASNO знаходить вулицю → будинок → чергу (напр. `23.1`); черга зберігається в `Addresses.OutageGroup`
  і перевіряється раз на тиждень; графік черги — у `OutageSchedules` (`Source = Yasno`);
- якщо YASNO не дав графіка — файл [outage-data-ua](https://github.com/uapowerguardkit/outage-data-ua) (`fact`; якщо дати немає —
  тижневий шаблон `preset`, тоді адреса позначається «не оновлено», бо шаблон орієнтовний); далі — останній збережений або ручний графік;
  якщо немає жодного — графік «невідомий», і правило ліфта для будинку не застосовується (про це попереджає «Планування»);
- графіки для замовлень на сьогодні й завтра оновлюються самі: при старті API, о 05:30 і далі кожні 3 год, а також перед «Сформувати маршрути»;
- адреса, яку YASNO не знайшов, отримує «не оновлено» з причиною; захист від ботів не обходиться — просто запасне джерело.

Наявну БД оновити без втрати даних (нова з `schema.sql` уже готова):

```bash
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-yasno.sql'
```

## Перепланування, повторні спроби, регулярні замовлення, сповіщення

- **«Перепланувати залишок дня»** — кнопка на «Плануванні» (сьогоднішній відправлений план) і на «Сьогодні».
  Можна позначити кур'єрів «вибув сьогодні». Переплановуються лише недоставлені зупинки; виконані й ті, де кур'єр «на місці», не змінюються.
  Старт кур'єра — остання позиція з телефона або остання виконана зупинка; враховуються поточний час і підтверджені дорожні події.
  Пояснення — «Чому так» → «Перепланування» («№12: передано від Олег до Ірина — …»). API: `POST /api/planning/{date}/replan`.
- **Повторні спроби**: «Не вдалося» → нове замовлення на завтра (`Source = Retry`, позначка «Повторна спроба N»), на плануванні розміщується першим.
  Після 2 повторних спроб — блок «Потребує уваги диспетчера» на «Плануванні» («Запланувати ще раз» / «Скасувати»).
- **«Регулярні замовлення»** — шаблони (дні тижня / щотижня / кожні N днів), товари, вікно, пауза. Фоновий сервіс
  о 18:00 створює замовлення на завтра, о `RECURRING_ORDERS_HOUR` (за замовчуванням 6:00) — на сьогодні, а після запуску API
  надолужує пропущене (`Source = Recurring`), дублів немає. Новий або змінений шаблон спрацьовує одразу.
- **Посилання для клієнта** `/t/{токен}` (без входу): статус, кур'єр, вікно прибуття ±15 хв, скільки зупинок перед клієнтом.
  Посилання — в «Замовлення» → натиснути рядок → деталі.
- **Сповіщення в Telegram**: картка клієнта → посилання/QR на бота (`t.me/<бот>?start=<код>`). Повідомлення — коли план відправлено
  кур'єрам і коли кур'єр позначив попередню зупинку. Без `TELEGRAM_BOT_TOKEN` — демо-режим (лише запис у журнал).
  «Журнал сповіщень» будується з історії статусів (коментар «сповіщено: …») і `RouteStops.NotifiedAt` — окремої таблиці немає.

Наявну БД оновити без втрати даних:

```bash
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage11.sql'
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage12.sql'
docker exec routeua-sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -f 65001 -i /database/upgrade-stage14.sql'   # автопідтвердження подій — увімкнено
```

### Демо Telegram-сповіщень

У демо-даних є клієнт **«Артем (демо)»** (вулиця Драгоманова, 6, 2 поверх) зі сталим кодом прив'язки `demo-artem`
і замовленням на сьогодні (дата запуску seed) з вікном 10:00–17:00 — легке й поруч зі складом, тож завжди потрапляє в план.

1. У `.env` задайте `TELEGRAM_BOT_TOKEN` (від @BotFather).
2. Дізнайтеся свій chat id: запустіть API, напишіть боту `/start` — він відповість «Підключено. Ваш chat id: N».
3. Впишіть його в `.env`: `DEMO_TELEGRAM_CHAT_ID=N` і перезапустіть API. Під час старту API прив'язує демо-клієнта
   до цього чату (без натискання «Start»), зокрема й після кожного `reset-db.ps1` — достатньо перезапустити API.
4. «Планування» → «Сформувати маршрути» → «Відправити кур'єрам» — прийде «Сьогодні доставка у вікні …».
   У кур'єра, якому дісталося замовлення Артема, позначте «Доставлено» на зупинці перед ним — прийде «Кур'єр буде через ~15 хв».

Якщо в картці демо-клієнта натиснути «Відв'язати», код зміниться і прив'язка з `.env` не спрацює до наступного `reset-db.ps1`.

## Геокодування й імпорт

- Нові адреси шукаються через OpenStreetMap Nominatim (`Geocoding:NominatimUrl` у `appsettings.json`) — потрібен інтернет.
  Якщо будинок уже є в БД, запит не надсилається.
- Імпорт замовлень: «Імпорт замовлень» → «Завантажити шаблон» → заповнити аркуш «Замовлення» → вибрати файл (.xlsx або .csv) →
  переглянути помилки → «Імпортувати». Рядки з помилками пропускаються.
