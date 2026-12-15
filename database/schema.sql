/* =====================================================================
   RouteUA — фізичний рівень БД (MS SQL Server 2022)
   Курсова робота з ТРПЗ, Шалимінов Артем, ІК-42
   ---------------------------------------------------------------------
   Позначки: [Д] довідник · [Дн] дані · [З] таблиця зв'язку (M:N)
   Політика цілісності: CASCADE лише для рядків «документа»
   (позиції замовлення, маршрути плану, зупинки, пояснення);
   решта — NO ACTION (заборона видалення, якщо є залежні записи).
   ===================================================================== */

-- Обов'язкові налаштування сесії: без QUOTED_IDENTIFIER ON SQL Server не дозволяє
-- створити фільтрований індекс (UX_Couriers_UserId). sqlcmd за замовчуванням ставить OFF.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF DB_ID(N'RouteUa') IS NULL CREATE DATABASE RouteUa;
GO
USE RouteUa;
GO

/* ============================ ДОВІДНИКИ =========================== */

-- [Д] Ролі користувачів
CREATE TABLE Roles (
    Id          INT IDENTITY PRIMARY KEY,
    Code        NVARCHAR(30)  NOT NULL UNIQUE,   -- PlatformAdmin, Owner, Dispatcher, Courier
    Name        NVARCHAR(100) NOT NULL
);

-- [Д] Статуси замовлень (слова, що використовуються в історії статусів)
CREATE TABLE OrderStatuses (
    Id          INT IDENTITY PRIMARY KEY,
    Code        NVARCHAR(30)  NOT NULL UNIQUE,   -- New, Planned, InDelivery, Delivered, Failed, Cancelled, Arrived
    Name        NVARCHAR(100) NOT NULL,
    IsFinal     BIT NOT NULL DEFAULT 0           -- кінцевий статус (далі змінювати не можна)
);

-- [Д] Типи транспорту
CREATE TABLE VehicleTypes (
    Id          INT IDENTITY PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL UNIQUE    -- Велосипед, Легковий авто, Бус
);

-- [Д] Типи дорожніх подій
CREATE TABLE RoadEventTypes (
    Id          INT IDENTITY PRIMARY KEY,
    Code        NVARCHAR(30)  NOT NULL UNIQUE,   -- closure, accident, jam, repair, damage
    Name        NVARCHAR(100) NOT NULL
);

-- [Д] Ключові об'єкти міста (мости, магістралі) — спільні для всієї платформи
CREATE TABLE KeyLocations (
    Id          INT IDENTITY PRIMARY KEY,
    Name        NVARCHAR(150) NOT NULL UNIQUE,   -- «міст Патона»
    Kind        NVARCHAR(20)  NOT NULL CHECK (Kind IN (N'Bridge', N'Road')),
    Latitude    DECIMAL(9,6)  NOT NULL,
    Longitude   DECIMAL(9,6)  NOT NULL,
    Aliases     NVARCHAR(500) NULL               -- інші назви через «;» для пошуку в тексті
);

-- [Д] Telegram-канали, які читає система
CREATE TABLE TelegramChannels (
    Id              INT IDENTITY PRIMARY KEY,
    Username        NVARCHAR(100) NOT NULL UNIQUE,  -- kyivpasstrans
    Title           NVARCHAR(200) NULL,
    IsActive        BIT NOT NULL DEFAULT 1,
    UseKeywordFilter BIT NOT NULL,                  -- 1 — новинний канал: у ШІ йдуть лише пости з ключовими словами (без DEFAULT, див. ER_MODEL)
    LastMessageId   BIGINT NULL,                    -- останній прочитаний пост
    LastCheckedAt   DATETIME2 NULL,                 -- коли канал читали востаннє (UTC)
    LastError       NVARCHAR(300) NULL              -- помилка останнього читання (NULL — усе гаразд)
);

/* ========================= БІЗНЕС І ЛЮДИ ========================== */

-- [Дн] Бізнес — клієнт платформи (tenant)
CREATE TABLE Businesses (
    Id                      INT IDENTITY PRIMARY KEY,
    Name                    NVARCHAR(200) NOT NULL,
    Phone                   NVARCHAR(30)  NULL,
    DepotAddress            NVARCHAR(300) NOT NULL,     -- склад, звідки виїжджають кур'єри
    DepotLatitude           DECIMAL(9,6)  NOT NULL,
    DepotLongitude          DECIMAL(9,6)  NOT NULL,
    LiftFloorThreshold      INT           NOT NULL DEFAULT 4,    -- з якого поверху потрібен ліфт
    LiftWeightThresholdKg   DECIMAL(8,2)  NOT NULL DEFAULT 10,   -- з якої ваги потрібен ліфт
    RatePerKm               DECIMAL(10,2) NOT NULL DEFAULT 0,    -- тариф оплати кур'єра
    RatePerDelivery         DECIMAL(10,2) NOT NULL DEFAULT 0,
    RatePerFloorOnFoot      DECIMAL(10,2) NOT NULL DEFAULT 0,    -- надбавка за поверх, якщо важке замовлення несли пішки (немає світла)
    RatePerHour             DECIMAL(10,2) NOT NULL DEFAULT 0,
    FuelPricePerLiter       DECIMAL(6,2)  NOT NULL DEFAULT 60,   -- ціна пального, грн/л (звіт «Економія»)
    BalancePriority         INT           NOT NULL DEFAULT 75    -- повзунок: 0 — менше км … 100 — максимально рівномірно
                            CHECK (BalancePriority BETWEEN 0 AND 100),
    AutoConfirmRoadEvents   BIT           NOT NULL DEFAULT 1,    -- події від ШІ підтверджуються самі, без диспетчера (за замовчуванням увімкнено)
    AutoConfirmMinConfidence DECIMAL(3,2) NOT NULL DEFAULT 0.8   -- …якщо впевненість ШІ не менша за цю
                            CHECK (AutoConfirmMinConfidence BETWEEN 0 AND 1),
    ApiKeyHash             NVARCHAR(200) NULL,                  -- для зовнішнього API
    IsActive                BIT NOT NULL DEFAULT 1,
    CreatedAt               DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

-- [Дн] Користувачі (адмін платформи — без бізнесу)
CREATE TABLE Users (
    Id              INT IDENTITY PRIMARY KEY,
    BusinessId      INT NULL REFERENCES Businesses(Id),
    RoleId          INT NOT NULL REFERENCES Roles(Id),
    Login           NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash    NVARCHAR(200) NOT NULL,
    FullName        NVARCHAR(200) NOT NULL,
    Phone           NVARCHAR(30)  NULL,
    IsActive        BIT NOT NULL DEFAULT 1,
    CreatedAt       DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

-- [Дн] Транспорт бізнесу (стоїть перед Couriers, бо кур'єр посилається на свою типову машину)
CREATE TABLE Vehicles (
    Id              INT IDENTITY PRIMARY KEY,
    BusinessId      INT NOT NULL REFERENCES Businesses(Id),
    VehicleTypeId   INT NOT NULL REFERENCES VehicleTypes(Id),
    Name            NVARCHAR(100) NOT NULL,          -- «Бус Renault»
    PlateNumber     NVARCHAR(20)  NULL,
    CapacityKg      DECIMAL(8,2)  NOT NULL,          -- місткість за вагою
    CapacitySeats   INT           NOT NULL,          -- місткість за кількістю місць (бутлів)
    FuelPer100Km    DECIMAL(5,2)  NULL,              -- для розрахунку економії пального
    IsActive        BIT NOT NULL DEFAULT 1
);

-- [Дн] Кур'єри бізнесу (1:1 з Users — обліковий запис кур'єра, якщо він користується застосунком).
--      Типова зміна і «своя» машина діють, коли на дату немає запису в CourierShifts.
CREATE TABLE Couriers (
    Id                  INT IDENTITY PRIMARY KEY,
    BusinessId          INT NOT NULL REFERENCES Businesses(Id),
    UserId              INT NULL REFERENCES Users(Id),
    FullName            NVARCHAR(200) NOT NULL,
    Phone               NVARCHAR(30)  NOT NULL,
    DefaultShiftStart   TIME NOT NULL DEFAULT '09:00',
    DefaultShiftEnd     TIME NOT NULL DEFAULT '18:00',
    DefaultVehicleId    INT NULL REFERENCES Vehicles(Id),   -- машина, на якій кур'єр зазвичай їздить
    IsActive            BIT NOT NULL DEFAULT 1,
    CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Couriers_DefaultShift CHECK (DefaultShiftStart < DefaultShiftEnd)
);
-- один користувач = максимум один кур'єр (реалізація 1:1)
CREATE UNIQUE INDEX UX_Couriers_UserId ON Couriers(UserId) WHERE UserId IS NOT NULL;

-- [Дн] Зміна кур'єра на конкретну дату: чи працює, з якої до якої години і на якій машині.
--      Запис з'являється, коли диспетчер зберіг блок «Хто працює» на сторінці «Планування».
--      IsWorking — без DEFAULT: для BIT-поля зі значенням за замовчуванням EF Core не надсилає false.
CREATE TABLE CourierShifts (
    Id          INT IDENTITY PRIMARY KEY,
    CourierId   INT  NOT NULL REFERENCES Couriers(Id),
    ShiftDate   DATE NOT NULL,
    StartTime   TIME NOT NULL,
    EndTime     TIME NOT NULL,
    VehicleId   INT  NULL REFERENCES Vehicles(Id),     -- NULL = будь-яка вільна машина
    IsWorking   BIT  NOT NULL,
    DropReason  NVARCHAR(200) NULL,                    -- кур'єр вибув посеред дня: чому (захворів, зламалась машина)
    CONSTRAINT UQ_CourierShifts UNIQUE (CourierId, ShiftDate),
    CONSTRAINT CK_CourierShifts_Time CHECK (StartTime < EndTime)
);

-- [Дн] Товари бізнесу
CREATE TABLE Products (
    Id              INT IDENTITY PRIMARY KEY,
    BusinessId      INT NOT NULL REFERENCES Businesses(Id),
    Name            NVARCHAR(200) NOT NULL,          -- «Вода 19 л»
    UnitWeightKg    DECIMAL(8,2)  NOT NULL,
    Price           DECIMAL(10,2) NOT NULL,
    IsActive        BIT NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Products_Business_Name UNIQUE (BusinessId, Name)
);

/* ======================== КЛІЄНТИ І АДРЕСИ ======================== */

-- [Дн] Клієнти бізнесу (у кожного бізнесу — свої)
CREATE TABLE Customers (
    Id          INT IDENTITY PRIMARY KEY,
    BusinessId  INT NOT NULL REFERENCES Businesses(Id),
    FullName    NVARCHAR(200) NOT NULL,
    Phone       NVARCHAR(30)  NOT NULL,
    Note        NVARCHAR(500) NULL,
    TelegramChatId   BIGINT NULL,                   -- чат клієнта з ботом (з'являється, коли клієнт натиснув «Start» за посиланням)
    TelegramLinkCode NVARCHAR(20) NULL,             -- випадковий код для посилання t.me/<бот>?start=<код>
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Customers_Business_Phone UNIQUE (BusinessId, Phone)
);
CREATE UNIQUE INDEX UX_Customers_TelegramLinkCode ON Customers(TelegramLinkCode) WHERE TelegramLinkCode IS NOT NULL;

-- [Дн] Адреси = будинки (спільні для платформи: координати, ліфт, графік світла не є персональними даними)
CREATE TABLE Addresses (
    Id          INT IDENTITY PRIMARY KEY,
    City        NVARCHAR(100) NOT NULL DEFAULT N'Київ',
    Street      NVARCHAR(200) NOT NULL,
    House       NVARCHAR(20)  NOT NULL,
    Latitude    DECIMAL(9,6)  NOT NULL,
    Longitude   DECIMAL(9,6)  NOT NULL,
    Floors      INT           NULL,                 -- поверховість будинку
    HasLift     BIT           NOT NULL DEFAULT 0,
    RiverBank   NVARCHAR(10)  NULL CHECK (RiverBank IN (N'Left', N'Right')),  -- берег Дніпра
    OutageGroup       NVARCHAR(10) NULL,              -- черга (група) відключень будинку за YASNO, напр. 23.1
    OutageGroupCheckedAt DATETIME2 NULL,              -- коли групу перевіряли в YASNO (UTC); раз на тиждень
    CONSTRAINT UQ_Addresses UNIQUE (City, Street, House)
);

-- [З] Адреси клієнта: розкладає M:N «Клієнт ↔ Адреса»; тут квартира і поверх (вони свої в кожного клієнта)
CREATE TABLE CustomerAddresses (
    Id          INT IDENTITY PRIMARY KEY,
    CustomerId  INT NOT NULL REFERENCES Customers(Id),
    AddressId   INT NOT NULL REFERENCES Addresses(Id),
    Label       NVARCHAR(50)  NULL,                 -- «дім», «офіс»
    Entrance    NVARCHAR(10)  NULL,                 -- під'їзд
    Floor       INT           NOT NULL DEFAULT 1,
    Apartment   NVARCHAR(20)  NULL,
    IsDefault   BIT NOT NULL DEFAULT 0,
    CONSTRAINT UQ_CustomerAddresses UNIQUE (CustomerId, AddressId, Apartment)
);

-- [Дн] Нотатки кур'єрів до адреси (у кожного бізнесу свої)
CREATE TABLE AddressNotes (
    Id          INT IDENTITY PRIMARY KEY,
    AddressId   INT NOT NULL REFERENCES Addresses(Id),
    BusinessId  INT NOT NULL REFERENCES Businesses(Id),
    CourierId   INT NULL REFERENCES Couriers(Id),
    Text        NVARCHAR(500) NOT NULL,             -- «вхід з двору», «код 1234»
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

/* =========================== ЗАМОВЛЕННЯ =========================== */

-- [Дн] Регулярне замовлення (шаблон): що, куди і як часто возити. Щоранку фоновий сервіс
--      створює з нього звичайне замовлення на сьогодні (Orders.RecurringOrderId, Source = Recurring).
--      Frequency: Weekly — щотижня в день тижня StartDate; EveryNDays — кожні IntervalDays днів від StartDate;
--      WeekDays — у дні тижня зі списку WeekDays («1,3,5»: 1 — понеділок … 7 — неділя).
--      IsActive — без DEFAULT (як CourierShifts.IsWorking): 0 — шаблон на паузі.
CREATE TABLE RecurringOrders (
    Id                  INT IDENTITY PRIMARY KEY,
    BusinessId          INT NOT NULL REFERENCES Businesses(Id),
    CustomerAddressId   INT NOT NULL REFERENCES CustomerAddresses(Id),
    Frequency           NVARCHAR(20) NOT NULL CHECK (Frequency IN (N'Weekly', N'EveryNDays', N'WeekDays')),
    IntervalDays        INT NULL CHECK (IntervalDays BETWEEN 1 AND 365),
    WeekDays            NVARCHAR(20) NULL,
    StartDate           DATE NOT NULL,
    WindowFrom          TIME NULL,
    WindowTo            TIME NULL,
    Comment             NVARCHAR(500) NULL,
    IsActive            BIT NOT NULL,
    LastGeneratedDate   DATE NULL,                  -- на яку дату замовлення створено востаннє
    CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_RecurringOrders_Window CHECK (WindowFrom IS NULL OR WindowTo IS NULL OR WindowFrom < WindowTo)
);

-- [З] Товари регулярного замовлення (рядки шаблону; ціну беремо з довідника в день створення замовлення)
CREATE TABLE RecurringOrderItems (
    Id                  INT IDENTITY PRIMARY KEY,
    RecurringOrderId    INT NOT NULL REFERENCES RecurringOrders(Id) ON DELETE CASCADE,
    ProductId           INT NOT NULL REFERENCES Products(Id),
    Quantity            INT NOT NULL CHECK (Quantity > 0),
    CONSTRAINT UQ_RecurringOrderItems UNIQUE (RecurringOrderId, ProductId)
);

-- [Дн] Замовлення (шапка документа). Клієнт визначається через CustomerAddressId (3НФ)
CREATE TABLE Orders (
    Id                  INT IDENTITY PRIMARY KEY,
    BusinessId          INT NOT NULL REFERENCES Businesses(Id),
    CustomerAddressId   INT NOT NULL REFERENCES CustomerAddresses(Id),
    DeliveryDate        DATE NOT NULL,
    WindowFrom          TIME NULL,                  -- вікно доставки клієнта
    WindowTo            TIME NULL,
    Comment             NVARCHAR(500) NULL,
    Source              NVARCHAR(20) NOT NULL DEFAULT N'Manual'
                        CONSTRAINT CK_Orders_Source CHECK (Source IN (N'Manual', N'Import', N'Api', N'Recurring', N'Retry')),
    TrackingToken       NVARCHAR(40) NOT NULL       -- випадковий токен публічної сторінки /t/{токен} для клієнта
                        CONSTRAINT DF_Orders_TrackingToken DEFAULT LOWER(REPLACE(CONVERT(NVARCHAR(36), NEWID()), N'-', N'')),
    RetryOfOrderId      INT NULL REFERENCES Orders(Id),            -- повторна спроба невдалої доставки цього замовлення
    RetryNumber         INT NOT NULL DEFAULT 0,                    -- 0 — звичайне, 1, 2 — номер повторної спроби
    RecurringOrderId    INT NULL REFERENCES RecurringOrders(Id),   -- створено з регулярного замовлення
    -- Ручні рішення диспетчера: алгоритм дотримується їх і при повторній побудові плану
    IgnoreLightRule     BIT NOT NULL DEFAULT 0,                    -- «все одно включити»: нести пішки, якщо немає світла
    ForcedCourierId     INT NULL REFERENCES Couriers(Id),          -- закріплено за цим кур'єром
    ExcludedFromPlan    BIT NOT NULL DEFAULT 0,                    -- «прибрано вручну»: не планувати на цю дату
    DispatcherNote      NVARCHAR(500) NULL,                        -- нотатка диспетчера про невдалу доставку («домовились на суботу»)
    CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Orders_Window CHECK (WindowFrom IS NULL OR WindowTo IS NULL OR WindowFrom < WindowTo)
);
CREATE UNIQUE INDEX UX_Orders_TrackingToken ON Orders(TrackingToken);
-- Захист від дублів: одна повторна спроба на невдале замовлення і одне замовлення з шаблону на дату.
CREATE UNIQUE INDEX UX_Orders_RetryOf ON Orders(RetryOfOrderId) WHERE RetryOfOrderId IS NOT NULL;
CREATE UNIQUE INDEX UX_Orders_Recurring_Date ON Orders(RecurringOrderId, DeliveryDate) WHERE RecurringOrderId IS NOT NULL;

-- [З] Позиції замовлення: розкладає M:N «Замовлення ↔ Товар» (рядки «чека»)
CREATE TABLE OrderItems (
    Id          INT IDENTITY PRIMARY KEY,
    OrderId     INT NOT NULL REFERENCES Orders(Id) ON DELETE CASCADE,
    ProductId   INT NOT NULL REFERENCES Products(Id),
    Quantity    INT NOT NULL CHECK (Quantity > 0),
    UnitPrice   DECIMAL(10,2) NOT NULL,             -- ціна на момент замовлення (може змінитись у довіднику)
    CONSTRAINT UQ_OrderItems UNIQUE (OrderId, ProductId)
);

-- [З] Історія статусів: розкладає M:N «Замовлення ↔ Статус» (прямого зв'язку замовлення-статус немає)
CREATE TABLE OrderStatusHistory (
    Id                  INT IDENTITY PRIMARY KEY,
    OrderId             INT NOT NULL REFERENCES Orders(Id),
    OrderStatusId       INT NOT NULL REFERENCES OrderStatuses(Id),
    ChangedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    ChangedByUserId     INT NULL REFERENCES Users(Id),
    Reason              NVARCHAR(300) NULL           -- напр. причина «Не вдалося»
);

/* ============================ МАРШРУТИ ============================ */

-- [Дн] План маршрутів на дату (один запуск «Сформувати маршрути»)
CREATE TABLE RoutePlans (
    Id                  INT IDENTITY PRIMARY KEY,
    BusinessId          INT NOT NULL REFERENCES Businesses(Id),
    PlanDate            DATE NOT NULL,
    Status              NVARCHAR(20) NOT NULL DEFAULT N'Draft'
                        CHECK (Status IN (N'Draft', N'Dispatched', N'Completed')),
    CreatedByUserId     INT NOT NULL REFERENCES Users(Id),
    CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    OptimizedKm         DECIMAL(9,2) NULL,          -- метрики «до/після»
    NaiveKm             DECIMAL(9,2) NULL,
    EconomyKm           DECIMAL(9,2) NULL,          -- план «мінімум км» до вирівнювання (щоб показати ціну рівномірності)
    EconomySpreadPercent INT NULL,                  -- розкид завантаження кур'єрів у тому плані, % зміни
    SpreadReason        NVARCHAR(300) NULL,         -- чому розкид більший за 20 % (NULL — усе гаразд)
    OptimizedMinutes    INT NULL,
    NaiveMinutes        INT NULL,
    ManualKm            DECIMAL(9,2) NOT NULL DEFAULT 0,   -- скільки км додали (відняли) ручні зміни після побудови
    UndoSnapshot        NVARCHAR(MAX) NULL          -- стан плану перед останньою ручною дією (JSON) — для «Скасувати»
);

-- [Дн] Маршрут одного кур'єра на одному транспорті в межах плану
--      (розкладає M:N «Кур'єр ↔ Транспорт»: хто і на чому їде в конкретний день)
CREATE TABLE Routes (
    Id              INT IDENTITY PRIMARY KEY,
    RoutePlanId     INT NOT NULL REFERENCES RoutePlans(Id) ON DELETE CASCADE,
    CourierId       INT NOT NULL REFERENCES Couriers(Id),
    VehicleId       INT NOT NULL REFERENCES Vehicles(Id),
    PlannedStart    DATETIME2 NULL,
    PlannedEnd      DATETIME2 NULL,
    PlannedKm       DECIMAL(9,2) NULL,
    ActualStart     DATETIME2 NULL,
    ActualEnd       DATETIME2 NULL,
    ActualKm        DECIMAL(9,2) NULL,
    CONSTRAINT UQ_Routes_Plan_Courier UNIQUE (RoutePlanId, CourierId)
);

-- [З] Зупинки маршруту: розкладає M:N «Маршрут ↔ Замовлення»
--     (замовлення може потрапити в кілька маршрутів, якщо доставку перенесли)
CREATE TABLE RouteStops (
    Id                  INT IDENTITY PRIMARY KEY,
    RouteId             INT NOT NULL REFERENCES Routes(Id) ON DELETE CASCADE,
    OrderId             INT NOT NULL REFERENCES Orders(Id),
    Sequence            INT NOT NULL,               -- порядок у маршруті
    PlannedArrival      DATETIME2 NULL,
    ActualArrival       DATETIME2 NULL,
    ServiceMinutes      INT NOT NULL DEFAULT 5,     -- час на передачу (з урахуванням поверху)
    NeedsLift           BIT NOT NULL DEFAULT 0,     -- правило «потрібен ліфт»
    NoPowerWarning      BIT NOT NULL DEFAULT 0,     -- на час прибуття за графіком немає світла
    WaitMinutes         INT NOT NULL DEFAULT 0,     -- скільки кур'єр чекає на місці (вікно клієнта або світло)
    ReloadBefore        BIT NOT NULL DEFAULT 0,     -- перед зупинкою — заїзд на склад за новою партією (наступний рейс)
    ManualNote          NVARCHAR(300) NULL,         -- «вручну» або «вручну, всупереч правилу: …» (NULL — так вирішив алгоритм)
    DeliveredLatitude   DECIMAL(9,6) NULL,          -- де кур'єр натиснув «Доставлено»
    DeliveredLongitude  DECIMAL(9,6) NULL,
    NotifiedAt          DATETIME2 NULL,             -- коли клієнту востаннє надіслали сповіщення про цю доставку (UTC)
    CONSTRAINT UQ_RouteStops_Sequence UNIQUE (RouteId, Sequence)
);

-- [Дн] Пояснення рішень алгоритму («чому так»)
CREATE TABLE RouteExplanations (
    Id              INT IDENTITY PRIMARY KEY,
    RoutePlanId     INT NOT NULL REFERENCES RoutePlans(Id) ON DELETE CASCADE,
    RouteStopId     INT NULL REFERENCES RouteStops(Id),   -- NULL = пояснення до плану загалом або до нерозміщеного замовлення
    OrderId         INT NULL REFERENCES Orders(Id),       -- замовлення, якого стосується пояснення (і нерозміщене)
    CourierId       INT NULL REFERENCES Couriers(Id),     -- кур'єр: чому без маршруту або чому не підійшов для замовлення
    Kind            NVARCHAR(30) NOT NULL,                -- Assignment, Outage, RoadEvent, Capacity, Postponed
    Text            NVARCHAR(500) NOT NULL,
    CreatedAt       DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

-- [Дн] Нарахування кур'єру за маршрут (1:1 з Routes)
CREATE TABLE CourierPayouts (
    Id              INT IDENTITY PRIMARY KEY,
    RouteId         INT NOT NULL REFERENCES Routes(Id),
    Amount          DECIMAL(10,2) NOT NULL,
    Km              DECIMAL(9,2)  NOT NULL,
    Deliveries      INT           NOT NULL,
    Hours           DECIMAL(5,2)  NOT NULL,
    FloorsOnFoot    INT           NOT NULL DEFAULT 0,     -- скільки поверхів ніс пішки, бо ліфт без світла (надбавка)
    IsPaid          BIT NOT NULL DEFAULT 0,
    PaidAt          DATETIME2 NULL,
    CONSTRAINT UQ_CourierPayouts_Route UNIQUE (RouteId)   -- реалізація 1:1
);

-- [Дн] Позиції кур'єра (остання відома / майже живе відстеження)
CREATE TABLE CourierLocations (
    Id          BIGINT IDENTITY PRIMARY KEY,
    CourierId   INT NOT NULL REFERENCES Couriers(Id),
    RecordedAt  DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Latitude    DECIMAL(9,6) NOT NULL,
    Longitude   DECIMAL(9,6) NOT NULL,
    EventType   NVARCHAR(20) NOT NULL CHECK (EventType IN (N'AppOpen', N'Status', N'Periodic'))
);

/* ===================== СВІТЛО, ПОДІЇ, TELEGRAM ==================== */

-- [Дн] Графік відключень за адресою (кеш з провайдера або ручне введення)
CREATE TABLE OutageSchedules (
    Id          INT IDENTITY PRIMARY KEY,
    AddressId   INT NOT NULL REFERENCES Addresses(Id),
    OutageDate  DATE NOT NULL,
    OffFrom     TIME NOT NULL,
    OffTo       TIME NOT NULL,
    Source      NVARCHAR(20) NOT NULL
        CONSTRAINT CK_OutageSchedules_Source CHECK (Source IN (N'Yasno', N'OutageDataUa', N'OutageDataUaPreset', N'Dtek', N'Manual', N'Demo')),
    FetchedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_OutageSchedules UNIQUE (AddressId, OutageDate, OffFrom)
);

-- [З] Перевірки графіків: коли й чим закінчився запит до джерела за будинком на дату.
-- Потрібно, щоб відрізняти «відключень немає» (перевірили, рядків в OutageSchedules нема) від «графік невідомий».
CREATE TABLE OutageChecks (
    AddressId   INT NOT NULL REFERENCES Addresses(Id),
    OutageDate  DATE NOT NULL,
    CheckedAt   DATETIME2 NOT NULL,                 -- UTC; повторно питаємо не частіше ніж раз на 3 год
    Source      NVARCHAR(20) NULL,                  -- звідки взято графік при останньому успішному оновленні (Yasno, OutageDataUa, ...)
    Error       NVARCHAR(300) NULL,                 -- NULL — оновлено успішно; інакше чому «не оновлено»
    CONSTRAINT PK_OutageChecks PRIMARY KEY (AddressId, OutageDate)
);

-- [Дн] Пости з Telegram-каналів (для дублів і посилання на джерело)
CREATE TABLE TelegramPosts (
    Id                  INT IDENTITY PRIMARY KEY,
    TelegramChannelId   INT NOT NULL REFERENCES TelegramChannels(Id),
    MessageId           BIGINT NOT NULL,
    Text                NVARCHAR(MAX) NOT NULL,
    PostedAt            DATETIME2 NOT NULL,
    Url                 NVARCHAR(300) NOT NULL,
    Status              NVARCHAR(20) NOT NULL DEFAULT N'New'
                        CHECK (Status IN (N'New', N'Skipped', N'Relevant', N'Irrelevant', N'Failed')),
                        -- Skipped — відсіяно фільтром ключових слів (у ШІ не йшов); Failed — ШІ недоступний або відповів не за схемою
    StatusNote          NVARCHAR(300) NULL,         -- пояснення: «дубль події №5», «немає GROQ_API_KEY»…
    ProcessedAt         DATETIME2 NULL,
    CONSTRAINT UQ_TelegramPosts UNIQUE (TelegramChannelId, MessageId)
);

-- [Дн] Дорожні події (з Telegram через ШІ або введені вручну)
CREATE TABLE RoadEvents (
    Id                  INT IDENTITY PRIMARY KEY,
    RoadEventTypeId     INT NOT NULL REFERENCES RoadEventTypes(Id),
    KeyLocationId       INT NULL REFERENCES KeyLocations(Id),     -- міст/магістраль, якщо розпізнано
    Latitude            DECIMAL(9,6) NULL,
    Longitude           DECIMAL(9,6) NULL,
    LocationText        NVARCHAR(300) NOT NULL,                  -- як написано в джерелі
    Direction           NVARCHAR(100) NULL,
    Severity            NVARCHAR(10) NOT NULL CHECK (Severity IN (N'Low', N'Medium', N'High')),
    StartsAt            DATETIME2 NOT NULL,
    EndsAt              DATETIME2 NULL,
    Status              NVARCHAR(20) NOT NULL DEFAULT N'New'
                        CHECK (Status IN (N'New', N'Confirmed', N'Rejected', N'Finished')),
    TelegramPostId      INT NULL REFERENCES TelegramPosts(Id),   -- NULL = введено вручну
    AiConfidence        DECIMAL(3,2) NULL,
    AutoConfirmed       BIT NOT NULL DEFAULT 0,                  -- підтверджено автоматично (бейдж «авто (ШІ)»)
    Advice              NVARCHAR(300) NULL,                      -- порада з поста: «об'їзд через Дарницький міст»
    ModeratedByUserId   INT NULL REFERENCES Users(Id),
    CreatedAt           DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
GO

/* ============================ ІНДЕКСИ ============================= */
CREATE INDEX IX_Users_Business            ON Users(BusinessId);
CREATE INDEX IX_Couriers_Business         ON Couriers(BusinessId);
CREATE INDEX IX_CourierShifts_Date        ON CourierShifts(ShiftDate);
CREATE INDEX IX_Vehicles_Business         ON Vehicles(BusinessId);
CREATE INDEX IX_Customers_Business        ON Customers(BusinessId);
CREATE INDEX IX_CustomerAddresses_Address ON CustomerAddresses(AddressId);
CREATE INDEX IX_AddressNotes_Address      ON AddressNotes(AddressId, BusinessId);
CREATE INDEX IX_Orders_Business_Date      ON Orders(BusinessId, DeliveryDate);
CREATE INDEX IX_Orders_CustomerAddress    ON Orders(CustomerAddressId);
CREATE INDEX IX_RecurringOrders_Business  ON RecurringOrders(BusinessId);
CREATE INDEX IX_OrderStatusHistory_Order  ON OrderStatusHistory(OrderId, ChangedAt);
CREATE INDEX IX_RoutePlans_Business_Date  ON RoutePlans(BusinessId, PlanDate);
CREATE INDEX IX_Routes_Courier            ON Routes(CourierId);
CREATE INDEX IX_RouteStops_Order          ON RouteStops(OrderId);
CREATE INDEX IX_CourierLocations_Courier  ON CourierLocations(CourierId, RecordedAt);
CREATE INDEX IX_OutageSchedules_Date      ON OutageSchedules(OutageDate);
CREATE INDEX IX_RoadEvents_Status_Time    ON RoadEvents(Status, StartsAt);
GO

/* ====================== УЯВЛЕННЯ (VIEWS) ========================== */

-- Поточний статус кожного замовлення (останній запис історії)
CREATE VIEW vw_OrderCurrentStatus AS
SELECT h.OrderId, s.Code AS StatusCode, s.Name AS StatusName, h.ChangedAt
FROM OrderStatusHistory h
JOIN OrderStatuses s ON s.Id = h.OrderStatusId
WHERE h.Id = (SELECT TOP 1 h2.Id FROM OrderStatusHistory h2
              WHERE h2.OrderId = h.OrderId
              ORDER BY h2.ChangedAt DESC, h2.Id DESC);
GO

-- Замовлення з клієнтом, адресою, вагою і поточним статусом (основа таблиці замовлень і звітів)
CREATE VIEW vw_OrderDetails AS
SELECT o.Id AS OrderId, o.BusinessId, o.DeliveryDate, o.WindowFrom, o.WindowTo, o.Source, o.RetryNumber,
       c.FullName AS CustomerName, c.Phone AS CustomerPhone,
       a.Street, a.House, ca.Apartment, ca.Floor, a.HasLift, a.RiverBank,
       a.Latitude, a.Longitude,
       SUM(oi.Quantity * p.UnitWeightKg) AS TotalWeightKg,
       SUM(oi.Quantity)                  AS TotalItems,
       SUM(oi.Quantity * oi.UnitPrice)   AS TotalPrice,
       cs.StatusCode, cs.StatusName
FROM Orders o
JOIN CustomerAddresses ca ON ca.Id = o.CustomerAddressId
JOIN Customers c          ON c.Id = ca.CustomerId
JOIN Addresses a          ON a.Id = ca.AddressId
JOIN OrderItems oi        ON oi.OrderId = o.Id
JOIN Products p           ON p.Id = oi.ProductId
LEFT JOIN vw_OrderCurrentStatus cs ON cs.OrderId = o.Id
GROUP BY o.Id, o.BusinessId, o.DeliveryDate, o.WindowFrom, o.WindowTo, o.Source, o.RetryNumber,
         c.FullName, c.Phone, a.Street, a.House, ca.Apartment, ca.Floor, a.HasLift,
         a.RiverBank, a.Latitude, a.Longitude, cs.StatusCode, cs.StatusName;
GO

-- Економія від оптимізації по планах («до/після»)
CREATE VIEW vw_PlanSavings AS
SELECT rp.Id AS RoutePlanId, rp.BusinessId, rp.PlanDate,
       rp.NaiveKm, rp.OptimizedKm,
       rp.NaiveKm - rp.OptimizedKm AS SavedKm,
       CASE WHEN rp.NaiveKm > 0
            THEN CAST(100.0 * (rp.NaiveKm - rp.OptimizedKm) / rp.NaiveKm AS DECIMAL(5,1)) END AS SavedPercent
FROM RoutePlans rp;
GO

-- Нарахування кур'єрам (основа звіту «Виплати за період»)
CREATE VIEW vw_CourierPayouts AS
SELECT c.BusinessId, c.Id AS CourierId, c.FullName AS CourierName,
       rp.PlanDate, cp.Km, cp.Deliveries, cp.Hours, cp.FloorsOnFoot, cp.Amount, cp.IsPaid, cp.PaidAt
FROM CourierPayouts cp
JOIN Routes r      ON r.Id = cp.RouteId
JOIN RoutePlans rp ON rp.Id = r.RoutePlanId
JOIN Couriers c    ON c.Id = r.CourierId;
GO

/* ===================== ПОЧАТКОВІ ДОВІДНИКИ ======================== */
INSERT INTO Roles (Code, Name) VALUES
 (N'PlatformAdmin', N'Адміністратор платформи'), (N'Owner', N'Власник бізнесу'),
 (N'Dispatcher', N'Диспетчер'), (N'Courier', N'Кур''єр');

INSERT INTO OrderStatuses (Code, Name, IsFinal) VALUES
 (N'New', N'Нове', 0), (N'Planned', N'Заплановано', 0), (N'InDelivery', N'В дорозі', 0),
 (N'Delivered', N'Доставлено', 1), (N'Failed', N'Не вдалося', 0), (N'Cancelled', N'Скасовано', 1),
 (N'Arrived', N'Кур''єр на місці', 0);   -- кур'єр натиснув «На місці» (етап 10)

INSERT INTO VehicleTypes (Name) VALUES (N'Велосипед'), (N'Легковий авто'), (N'Бус');

INSERT INTO RoadEventTypes (Code, Name) VALUES
 (N'closure', N'Перекриття'), (N'accident', N'ДТП'), (N'jam', N'Затор'),
 (N'repair', N'Ремонт дороги'), (N'damage', N'Пошкодження дороги');

INSERT INTO KeyLocations (Name, Kind, Latitude, Longitude, Aliases) VALUES
 (N'Північний міст',                 N'Bridge', 50.4930, 30.5470, N'Московський міст;Північний'),
 (N'Подільсько-Воскресенський міст', N'Bridge', 50.4780, 30.5290, N'Подільський міст;Подільсько-Воскресенський'),
 (N'міст Метро',                     N'Bridge', 50.4440, 30.5700, N'Метро міст;мост Метро'),
 (N'міст Патона',                    N'Bridge', 50.4250, 30.5750, N'Патона;мост Патона'),
 (N'Дарницький міст',                N'Bridge', 50.4120, 30.5890, N'Дарницький'),
 (N'Південний міст',                 N'Bridge', 50.3940, 30.6070, N'Південний');

GO
