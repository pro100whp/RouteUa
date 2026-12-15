/* =====================================================================
   RouteUA — демо-дані (seed). Запускати ПІСЛЯ schema.sql на чистій БД.
   Сценарій: бізнес «Чиста вода» (доставка питної води, Київ).
   ---------------------------------------------------------------------
   - Склад — лівий берег (вул. Бориспільська, 9).
   - 40 реальних будинків Києва на обох берегах, координати з OpenStreetMap.
   - Користувачі: адмін платформи, власник, диспетчер, 4 кур'єри (courier1..courier4). Пароль у всіх: Demo123!
     У БД лише хеш BCrypt (work factor 11), сам пароль не зберігається.
   - Замовлення на СЬОГОДНІ й ЗАВТРА (дата рахується під час запуску,
     за київським часом), кожне з історією статусів «Нове».
   - Демо-клієнт «Артем (демо)» для показу Telegram-сповіщень (код прив'язки demo-artem, замовлення на сьогодні).
   - Для демо планування: графіки відключень світла і дорожні події на мостах.
   - 4 одиниці транспорту на 4 кур'єрів; у Дениса сьогодні окрема зміна 12:00–18:00 (CourierShifts).
   ===================================================================== */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;   -- будь-яка помилка → відкат усього seed
GO

USE RouteUa;
GO

IF EXISTS (SELECT 1 FROM Businesses WHERE Name = N'Чиста вода')
BEGIN
    RAISERROR(N'Демо-дані вже завантажені. Щоб завантажити заново, перестворіть БД зі schema.sql.', 16, 1);
    SET NOEXEC ON;   -- решту скрипта не виконувати
END
GO

BEGIN TRANSACTION;

-- Сьогоднішня дата за Києвом (контейнер SQL Server живе в UTC)
DECLARE @today    DATE = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'FLE Standard Time' AS DATE);
DECLARE @tomorrow DATE = DATEADD(DAY, 1, @today);

-- Ідентифікатори довідників (їх створив schema.sql)
DECLARE @roleAdmin      INT = (SELECT Id FROM Roles WHERE Code = N'PlatformAdmin');
DECLARE @roleOwner      INT = (SELECT Id FROM Roles WHERE Code = N'Owner');
DECLARE @roleDispatcher INT = (SELECT Id FROM Roles WHERE Code = N'Dispatcher');
DECLARE @roleCourier    INT = (SELECT Id FROM Roles WHERE Code = N'Courier');
DECLARE @statusNew      INT = (SELECT Id FROM OrderStatuses WHERE Code = N'New');
DECLARE @typeBike       INT = (SELECT Id FROM VehicleTypes WHERE Name = N'Велосипед');
DECLARE @typeCar        INT = (SELECT Id FROM VehicleTypes WHERE Name = N'Легковий авто');
DECLARE @typeVan        INT = (SELECT Id FROM VehicleTypes WHERE Name = N'Бус');

/* ----------------------------- БІЗНЕС ----------------------------- */
INSERT INTO Businesses (Name, Phone, DepotAddress, DepotLatitude, DepotLongitude,
                        LiftFloorThreshold, LiftWeightThresholdKg, RatePerKm, RatePerDelivery, RatePerHour, RatePerFloorOnFoot,
                        AutoConfirmRoadEvents, AutoConfirmMinConfidence)
VALUES (N'Чиста вода', N'+380441234567', N'Київ, вулиця Бориспільська, 9 (склад)', 50.429481, 30.664908,
        4, 10, 8.00, 25.00, 0, 5.00,
        1, 0.80);   -- події з Telegram, де ШІ впевнений на 80%+ і місце розпізнано, підтверджуються самі (вимкнути — у «Налаштуваннях»)
DECLARE @businessId INT = SCOPE_IDENTITY();

/* --------------------------- КОРИСТУВАЧІ --------------------------- */
-- Пароль для всіх: Demo123!  (нижче — його BCrypt-хеші; у кожного своя «сіль», тому хеші різні)
INSERT INTO Users (BusinessId, RoleId, Login, PasswordHash, FullName, Phone) VALUES
 (@businessId, @roleOwner,      N'owner',      N'$2a$11$fRaUAgCD/4eBJ8Gl9EXSdOMuXx.lT/hTvLByFSGiplwKLNxJb5qfC', N'Василь Петренко',   N'+380671000001'),
 (@businessId, @roleDispatcher, N'dispatcher', N'$2a$11$tHyC0aldwyv6oOEuekIH7.h9yq6XMo13YxXbCWcVddCHXsIvMr6t6', N'Ольга Кузьменко',   N'+380671000002'),
 (@businessId, @roleCourier,    N'courier1',   N'$2a$11$U2UthS4Na9mlmXKkMY0dGub8dylKvl1OYjkpf5QpMaypqb8J3CXMO', N'Олег Сидоренко',    N'+380671000011'),
 (@businessId, @roleCourier,    N'courier2',   N'$2a$11$4dumjIZO2BQwmmxD.3JvsumiSfB4lGc63HzfR4SSC9VECpSHMOqy6', N'Тарас Мазур',       N'+380671000012'),
 (@businessId, @roleCourier,    N'courier3',   N'$2a$11$wAEdqkGzabP7Slk1YBXR7edVU9Mcp892V1ns/eDZJtGKpfwG5PMcG', N'Микола Остапенко',  N'+380671000013'),
 (@businessId, @roleCourier,    N'courier4',   N'$2a$11$Z0lE2qlsosOYp7y4306OYuKU2PGTXc7c7JCDDEqsTl4F3Ji0Kw30i', N'Денис Яковенко',    N'+380671000014');

-- Адміністратор платформи: не належить жодному бізнесу (BusinessId = NULL)
INSERT INTO Users (BusinessId, RoleId, Login, PasswordHash, FullName) VALUES
 (NULL, @roleAdmin, N'admin', N'$2a$11$H1gkTg6iChIHVXOhnjSPeeQ8d8DF5bjlJkRRFT4kAXQa1rn1zQAYK', N'Адміністратор платформи');

DECLARE @dispatcherId INT = (SELECT Id FROM Users WHERE Login = N'dispatcher');

/* ---------------------------- ТРАНСПОРТ ---------------------------- */
-- Місткість у місцях = скільки бутлів 19 л уміщається.
-- 4 одиниці транспорту на 4 кур'єрів — щоб у демо працювали всі.
INSERT INTO Vehicles (BusinessId, VehicleTypeId, Name, PlateNumber, CapacityKg, CapacitySeats, FuelPer100Km) VALUES
 (@businessId, @typeVan,  N'Бус Renault Master',          N'AA1234KT', 1200, 60, 11.5),
 (@businessId, @typeCar,  N'Skoda Fabia Combi',           N'AA5678KT',  350, 15,  6.5),
 (@businessId, @typeCar,  N'Renault Logan MCV',           N'AA9012KT',  300, 12,  6.0),
 (@businessId, @typeBike, N'Вантажний велосипед з кошем', NULL,          60,  3, NULL);

/* ----------------------------- КУР'ЄРИ ----------------------------- */
-- Кожен кур'єр пов'язаний зі своїм обліковим записом (1:1 через Couriers.UserId).
-- Типова зміна 09:00–18:00 (DEFAULT у схемі) і «своя» машина.
INSERT INTO Couriers (BusinessId, UserId, FullName, Phone, DefaultVehicleId)
SELECT @businessId, u.Id, u.FullName, u.Phone,
       (SELECT v.Id FROM Vehicles v WHERE v.BusinessId = @businessId AND v.Name = CASE u.Login
            WHEN N'courier1' THEN N'Бус Renault Master'
            WHEN N'courier2' THEN N'Skoda Fabia Combi'
            WHEN N'courier4' THEN N'Renault Logan MCV'
            ELSE N'Вантажний велосипед з кошем' END)
FROM Users u
WHERE u.BusinessId = @businessId AND u.RoleId = @roleCourier;

-- Зміна на сьогодні, що відрізняється від типової: Денис виходить лише з 12:00 (демо «Хто працює сьогодні»).
INSERT INTO CourierShifts (CourierId, ShiftDate, StartTime, EndTime, VehicleId, IsWorking)
SELECT c.Id, @today, '12:00', '18:00', c.DefaultVehicleId, 1
FROM Couriers c JOIN Users u ON u.Id = c.UserId
WHERE u.Login = N'courier4';

/* ----------------------------- ТОВАРИ ------------------------------ */
-- Вага одиниці — з тарою (бутель 19 л важить ~20 кг)
INSERT INTO Products (BusinessId, Name, UnitWeightKg, Price) VALUES
 (@businessId, N'Вода питна 19 л',  20.00, 120.00),
 (@businessId, N'Вода питна 6 л',    6.30,  55.00),
 (@businessId, N'Помпа механічна',   0.40, 250.00);

DECLARE @productWater19 INT = (SELECT Id FROM Products WHERE BusinessId = @businessId AND Name = N'Вода питна 19 л');
DECLARE @productWater6  INT = (SELECT Id FROM Products WHERE BusinessId = @businessId AND Name = N'Вода питна 6 л');
DECLARE @productPump    INT = (SELECT Id FROM Products WHERE BusinessId = @businessId AND Name = N'Помпа механічна');

/* ------------------------ АДРЕСИ (БУДИНКИ) ------------------------- */
-- Ліфт є, якщо в будинку 6+ поверхів (за ДБН ліфт обов'язковий з 6 поверху)
INSERT INTO Addresses (Street, House, Latitude, Longitude, Floors, HasLift, RiverBank) VALUES
 (N'вулиця Хрещатик'                              , N'22' , 50.449847, 30.523093,  7, 1, N'Right'),
 (N'вулиця Велика Васильківська'                  , N'72' , 50.432338, 30.515660,  8, 1, N'Right'),
 (N'вулиця Саксаганського'                        , N'120', 50.445573, 30.495496,  7, 1, N'Right'),
 (N'вулиця Богдана Хмельницького'                 , N'32' , 50.446836, 30.510857,  5, 0, N'Right'),
 (N'вулиця Січових Стрільців'                     , N'21' , 50.456272, 30.501732,  4, 0, N'Right'),
 (N'проспект Берестейський'                       , N'15' , 50.449243, 30.475873,  5, 0, N'Right'),
 (N'вулиця Антоновича'                            , N'50' , 50.432333, 30.511933,  2, 0, N'Right'),
 (N'бульвар Лесі Українки'                        , N'26' , 50.426884, 30.538649, 10, 1, N'Right'),
 (N'вулиця Ярославська'                           , N'39' , 50.470299, 30.514838,  4, 0, N'Right'),
 (N'вулиця Межигірська'                           , N'28' , 50.468938, 30.513027,  6, 1, N'Right'),
 (N'вулиця Петра Сагайдачного'                    , N'25' , 50.460255, 30.522637,  3, 0, N'Right'),
 (N'проспект Оболонський'                         , N'22' , 50.509835, 30.503467,  9, 1, N'Right'),
 (N'проспект Володимира Івасюка'                  , N'8'  , 50.497415, 30.520470, 13, 1, N'Right'),
 (N'вулиця Левка Лук''яненка'                     , N'18' , 50.510834, 30.505386, 16, 1, N'Right'),
 (N'проспект Голосіївський'                       , N'76' , 50.396272, 30.508404, 24, 1, N'Right'),
 (N'вулиця Велика Васильківська'                  , N'30' , 50.438382, 30.515620,  5, 0, N'Right'),
 (N'проспект Академіка Палладіна'                 , N'20' , 50.461056, 30.357129, 22, 1, N'Right'),
 (N'вулиця Борщагівська'                          , N'154', 50.446541, 30.443703,  9, 1, N'Right'),
 (N'вулиця Жилянська'                             , N'75' , 50.439005, 30.498697, 13, 1, N'Right'),
 (N'Кловський узвіз'                              , N'7'  , 50.440494, 30.538968, 10, 1, N'Right'),
 (N'вулиця Івана Мазепи'                          , N'3'  , 50.443786, 30.546311,  5, 0, N'Right'),
 (N'проспект Повітряних Сил'                      , N'52' , 50.424493, 30.458034,  9, 1, N'Right'),
 (N'вулиця Ревуцького'                            , N'7'  , 50.420447, 30.642454, 16, 1, N'Left'),
 (N'вулиця Драгоманова'                           , N'6'  , 50.415345, 30.634450,  3, 0, N'Left'),
 (N'вулиця Анни Ахматової'                        , N'13' , 50.407474, 30.634969, 28, 1, N'Left'),
 (N'проспект Миколи Бажана'                       , N'8'  , 50.393510, 30.611602,  2, 0, N'Left'),
 (N'Харківське шосе'                              , N'56' , 50.424144, 30.643857, 18, 1, N'Left'),
 (N'вулиця Срібнокільська'                        , N'12' , 50.399421, 30.624764, 25, 1, N'Left'),
 (N'вулиця Княжий Затон'                          , N'9'  , 50.402098, 30.624170, 25, 1, N'Left'),
 (N'вулиця Олександра Кошиця'                     , N'7'  , 50.405463, 30.644451, 10, 1, N'Left'),
 (N'вулиця Миколи Закревського'                   , N'47' , 50.507574, 30.617768,  3, 0, N'Left'),
 (N'проспект Червоної Калини'                     , N'8'  , 50.501770, 30.594252,  9, 1, N'Left'),
 (N'вулиця Сержа Лифаря'                          , N'5'  , 50.510800, 30.614890,  9, 1, N'Left'),
 (N'Русанівська набережна'                        , N'10' , 50.439783, 30.592371,  9, 1, N'Left'),
 (N'проспект Воскресенський'                      , N'36' , 50.484805, 30.595179,  3, 0, N'Left'),
 (N'Дніпровська набережна'                        , N'19' , 50.407646, 30.611236, 21, 1, N'Left'),
 (N'вулиця Березняківська'                        , N'30' , 50.425095, 30.612147, 16, 1, N'Left'),
 (N'Русанівський бульвар'                         , N'9'  , 50.439194, 30.595270,  9, 1, N'Left'),
 (N'вулиця Митрополита Андрея Шептицького'        , N'4'  , 50.453644, 30.598587, 11, 1, N'Left'),
 (N'проспект Соборності'                          , N'15' , 50.438133, 30.615000,  8, 1, N'Left');

/* ----------------------------- КЛІЄНТИ ----------------------------- */
INSERT INTO Customers (BusinessId, FullName, Phone, Note) VALUES
 (@businessId, N'Олена Коваленко', N'+380501110001', NULL),
 (@businessId, N'Андрій Шевчук', N'+380501110002', NULL),
 (@businessId, N'ТОВ «Альфа-Дизайн»', N'+380501110003', N'Офіс, оплата за рахунком'),
 (@businessId, N'Ірина Бондар', N'+380501110004', NULL),
 (@businessId, N'Максим Ткаченко', N'+380501110005', NULL),
 (@businessId, N'Наталія Мельник', N'+380501110006', NULL),
 (@businessId, N'Сергій Кравченко', N'+380501110007', NULL),
 (@businessId, N'Юлія Олійник', N'+380501110008', NULL),
 (@businessId, N'Кав''ярня «Зерно»', N'+380501110009', N'Дві точки, доставка до відкриття'),
 (@businessId, N'Дмитро Лисенко', N'+380501110010', NULL),
 (@businessId, N'Тетяна Савченко', N'+380501110011', NULL),
 (@businessId, N'Віктор Руденко', N'+380501110012', NULL),
 (@businessId, N'Оксана Марченко', N'+380501110013', NULL),
 (@businessId, N'Стоматологія «Усмішка»', N'+380501110014', N'Дві клініки'),
 (@businessId, N'Роман Гончаренко', N'+380501110015', NULL),
 (@businessId, N'Людмила Поліщук', N'+380501110016', NULL),
 (@businessId, N'Павло Литвиненко', N'+380501110017', NULL),
 (@businessId, N'Анна Ковальчук', N'+380501110018', NULL),
 (@businessId, N'Ігор Бойко', N'+380501110019', NULL),
 (@businessId, N'Світлана Ткачук', N'+380501110020', NULL),
 (@businessId, N'ТОВ «Дніпро-Логістик»', N'+380501110021', N'Офіс і склад'),
 (@businessId, N'Олег Мороз', N'+380501110022', NULL),
 (@businessId, N'Марія Захарченко', N'+380501110023', NULL),
 (@businessId, N'Вадим Павленко', N'+380501110024', NULL),
 (@businessId, N'Катерина Шевченко', N'+380501110025', NULL);

-- Демо-клієнт для показу Telegram-сповіщень на захисті. Код прив'язки сталий (t.me/<бот>?start=demo-artem),
-- а чат підставляє API під час старту зі змінної DEMO_TELEGRAM_CHAT_ID у .env (див. README, «Демо Telegram-сповіщень»).
INSERT INTO Customers (BusinessId, FullName, Phone, Note, TelegramLinkCode) VALUES
 (@businessId, N'Артем (демо)', N'+380501110099', N'Демо Telegram-сповіщень', N'demo-artem');

/* ------------------ АДРЕСИ КЛІЄНТІВ (M:N клієнт ↔ будинок) ------------------ */
-- Тут квартира, під'їзд і поверх: будинок спільний, а вони в кожного клієнта свої.
-- У будинках Ахматової, 13 і Палладіна, 20 живе по двоє клієнтів (для демо склеювання замовлень).
-- Тимчасова таблиця #CustomerAddressKeys потрібна лише цьому скрипту: щоб нижче знайти адресу клієнта за коротким ключем.
CREATE TABLE #CustomerAddressKeys (KeyName NVARCHAR(50) PRIMARY KEY, CustomerAddressId INT NOT NULL);

-- Олена Коваленко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 15, N'87', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110001' AND a.Street = N'проспект Голосіївський' AND a.House = N'76';
INSERT INTO #CustomerAddressKeys VALUES (N'c01-holosiivskyi76', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', N'1', 3, N'оф. 305', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110001' AND a.Street = N'вулиця Хрещатик' AND a.House = N'22';
INSERT INTO #CustomerAddressKeys VALUES (N'c01-khreshchatyk22', SCOPE_IDENTITY());
-- Андрій Шевчук
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'3', 7, N'41', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110002' AND a.Street = N'проспект Оболонський' AND a.House = N'22';
INSERT INTO #CustomerAddressKeys VALUES (N'c02-obolonskyi22', SCOPE_IDENTITY());
-- ТОВ «Альфа-Дизайн»
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', N'1', 8, N'оф. 812', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110003' AND a.Street = N'бульвар Лесі Українки' AND a.House = N'26';
INSERT INTO #CustomerAddressKeys VALUES (N'c03-lesiukrainky26', SCOPE_IDENTITY());
-- Ірина Бондар
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'4', 12, N'96', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110004' AND a.Street = N'вулиця Ревуцького' AND a.House = N'7';
INSERT INTO #CustomerAddressKeys VALUES (N'c04-revutskoho7', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'батьки', N'2', 9, N'33', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110004' AND a.Street = N'вулиця Олександра Кошиця' AND a.House = N'7';
INSERT INTO #CustomerAddressKeys VALUES (N'c04-koshytsia7', SCOPE_IDENTITY());
-- Максим Ткаченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 22, N'174', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110005' AND a.Street = N'вулиця Анни Ахматової' AND a.House = N'13';
INSERT INTO #CustomerAddressKeys VALUES (N'c05-akhmatovoi13', SCOPE_IDENTITY());
-- Наталія Мельник
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 5, N'31', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110006' AND a.Street = N'вулиця Анни Ахматової' AND a.House = N'13';
INSERT INTO #CustomerAddressKeys VALUES (N'c06-akhmatovoi13', SCOPE_IDENTITY());
-- Сергій Кравченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 18, N'142', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110007' AND a.Street = N'проспект Академіка Палладіна' AND a.House = N'20';
INSERT INTO #CustomerAddressKeys VALUES (N'c07-palladina20', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', N'1', 2, N'оф. 21', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110007' AND a.Street = N'проспект Берестейський' AND a.House = N'15';
INSERT INTO #CustomerAddressKeys VALUES (N'c07-beresteiskyi15', SCOPE_IDENTITY());
-- Юлія Олійник
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 3, N'17', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110008' AND a.Street = N'проспект Академіка Палладіна' AND a.House = N'20';
INSERT INTO #CustomerAddressKeys VALUES (N'c08-palladina20', SCOPE_IDENTITY());
-- Кав'ярня «Зерно»
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'Поділ', NULL, 1, NULL, 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110009' AND a.Street = N'вулиця Ярославська' AND a.House = N'39';
INSERT INTO #CustomerAddressKeys VALUES (N'c09-yaroslavska39', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'Контрактова', NULL, 1, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110009' AND a.Street = N'вулиця Петра Сагайдачного' AND a.House = N'25';
INSERT INTO #CustomerAddressKeys VALUES (N'c09-sahaidachnoho25', SCOPE_IDENTITY());
-- Дмитро Лисенко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 6, N'24', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110010' AND a.Street = N'вулиця Межигірська' AND a.House = N'28';
INSERT INTO #CustomerAddressKeys VALUES (N'c10-mezhyhirska28', SCOPE_IDENTITY());
-- Тетяна Савченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'3', 11, N'64', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110011' AND a.Street = N'проспект Володимира Івасюка' AND a.House = N'8';
INSERT INTO #CustomerAddressKeys VALUES (N'c11-ivasiuka8', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'мама', N'2', 14, N'88', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110011' AND a.Street = N'вулиця Левка Лук''яненка' AND a.House = N'18';
INSERT INTO #CustomerAddressKeys VALUES (N'c11-lukianenka18', SCOPE_IDENTITY());
-- Віктор Руденко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 6, N'18', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110012' AND a.Street = N'вулиця Велика Васильківська' AND a.House = N'72';
INSERT INTO #CustomerAddressKeys VALUES (N'c12-vvasylkivska72', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'магазин', NULL, 1, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110012' AND a.Street = N'вулиця Антоновича' AND a.House = N'50';
INSERT INTO #CustomerAddressKeys VALUES (N'c12-antonovycha50', SCOPE_IDENTITY());
-- Оксана Марченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 4, N'9', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110013' AND a.Street = N'вулиця Саксаганського' AND a.House = N'120';
INSERT INTO #CustomerAddressKeys VALUES (N'c13-saksahanskoho120', SCOPE_IDENTITY());
-- Стоматологія «Усмішка»
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'клініка 1', NULL, 2, NULL, 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110014' AND a.Street = N'вулиця Богдана Хмельницького' AND a.House = N'32';
INSERT INTO #CustomerAddressKeys VALUES (N'c14-khmelnytskoho32', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'клініка 2', NULL, 1, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110014' AND a.Street = N'вулиця Січових Стрільців' AND a.House = N'21';
INSERT INTO #CustomerAddressKeys VALUES (N'c14-sichovykh21', SCOPE_IDENTITY());
-- Роман Гончаренко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 10, N'55', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110015' AND a.Street = N'вулиця Жилянська' AND a.House = N'75';
INSERT INTO #CustomerAddressKeys VALUES (N'c15-zhylianska75', SCOPE_IDENTITY());
-- Людмила Поліщук
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 8, N'29', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110016' AND a.Street = N'Кловський узвіз' AND a.House = N'7';
INSERT INTO #CustomerAddressKeys VALUES (N'c16-klovskyi7', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', NULL, 2, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110016' AND a.Street = N'вулиця Івана Мазепи' AND a.House = N'3';
INSERT INTO #CustomerAddressKeys VALUES (N'c16-mazepy3', SCOPE_IDENTITY());
-- Павло Литвиненко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 7, N'40', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110017' AND a.Street = N'проспект Повітряних Сил' AND a.House = N'52';
INSERT INTO #CustomerAddressKeys VALUES (N'c17-povitrianykh52', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', NULL, 1, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110017' AND a.Street = N'вулиця Борщагівська' AND a.House = N'154';
INSERT INTO #CustomerAddressKeys VALUES (N'c17-borshchahivska154', SCOPE_IDENTITY());
-- Анна Ковальчук
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 3, N'7', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110018' AND a.Street = N'вулиця Велика Васильківська' AND a.House = N'30';
INSERT INTO #CustomerAddressKeys VALUES (N'c18-vvasylkivska30', SCOPE_IDENTITY());
-- Ігор Бойко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'3', 16, N'121', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110019' AND a.Street = N'Харківське шосе' AND a.House = N'56';
INSERT INTO #CustomerAddressKeys VALUES (N'c19-kharkivske56', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', NULL, 2, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110019' AND a.Street = N'вулиця Драгоманова' AND a.House = N'6';
INSERT INTO #CustomerAddressKeys VALUES (N'c19-drahomanova6', SCOPE_IDENTITY());
-- Світлана Ткачук
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 20, N'160', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110020' AND a.Street = N'вулиця Срібнокільська' AND a.House = N'12';
INSERT INTO #CustomerAddressKeys VALUES (N'c20-sribnokilska12', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'мама', N'3', 24, N'190', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110020' AND a.Street = N'вулиця Княжий Затон' AND a.House = N'9';
INSERT INTO #CustomerAddressKeys VALUES (N'c20-kniazhyizaton9', SCOPE_IDENTITY());
-- ТОВ «Дніпро-Логістик»
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'склад', NULL, 2, NULL, 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110021' AND a.Street = N'проспект Миколи Бажана' AND a.House = N'8';
INSERT INTO #CustomerAddressKeys VALUES (N'c21-bazhana8', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', N'1', 9, N'оф. 90', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110021' AND a.Street = N'Дніпровська набережна' AND a.House = N'19';
INSERT INTO #CustomerAddressKeys VALUES (N'c21-dniprovska19', SCOPE_IDENTITY());
-- Олег Мороз
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 3, N'11', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110022' AND a.Street = N'вулиця Миколи Закревського' AND a.House = N'47';
INSERT INTO #CustomerAddressKeys VALUES (N'c22-zakrevskoho47', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дача в місті', N'4', 9, N'70', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110022' AND a.Street = N'проспект Червоної Калини' AND a.House = N'8';
INSERT INTO #CustomerAddressKeys VALUES (N'c22-chervonoikalyny8', SCOPE_IDENTITY());
-- Марія Захарченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'2', 8, N'47', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110023' AND a.Street = N'вулиця Сержа Лифаря' AND a.House = N'5';
INSERT INTO #CustomerAddressKeys VALUES (N'c23-lyfaria5', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'магазин', NULL, 1, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110023' AND a.Street = N'проспект Воскресенський' AND a.House = N'36';
INSERT INTO #CustomerAddressKeys VALUES (N'c23-voskresenskyi36', SCOPE_IDENTITY());
-- Вадим Павленко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 9, N'62', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110024' AND a.Street = N'Русанівська набережна' AND a.House = N'10';
INSERT INTO #CustomerAddressKeys VALUES (N'c24-rusanivska10', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'батьки', N'2', 4, N'15', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110024' AND a.Street = N'Русанівський бульвар' AND a.House = N'9';
INSERT INTO #CustomerAddressKeys VALUES (N'c24-rusanivskyibulv9', SCOPE_IDENTITY());
-- Катерина Шевченко
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'3', 14, N'99', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110025' AND a.Street = N'вулиця Березняківська' AND a.House = N'30';
INSERT INTO #CustomerAddressKeys VALUES (N'c25-bereznakivska30', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'офіс', NULL, 2, NULL, 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110025' AND a.Street = N'вулиця Митрополита Андрея Шептицького' AND a.House = N'4';
INSERT INTO #CustomerAddressKeys VALUES (N'c25-sheptytskoho4', SCOPE_IDENTITY());
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'мама', N'1', 6, N'23', 0
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110025' AND a.Street = N'проспект Соборності' AND a.House = N'15';
INSERT INTO #CustomerAddressKeys VALUES (N'c25-sobornosti15', SCOPE_IDENTITY());
-- Артем (демо): лівий берег поруч зі складом, 2 поверх без ліфта — правило світла і мости йому не заважають
INSERT INTO CustomerAddresses (CustomerId, AddressId, Label, Entrance, Floor, Apartment, IsDefault)
SELECT c.Id, a.Id, N'дім', N'1', 2, N'5', 1
FROM Customers c, Addresses a
WHERE c.BusinessId = @businessId AND c.Phone = N'+380501110099' AND a.Street = N'вулиця Драгоманова' AND a.House = N'6';
INSERT INTO #CustomerAddressKeys VALUES (N'demo-drahomanova6', SCOPE_IDENTITY());

/* --------------------------- ЗАМОВЛЕННЯ ---------------------------- */
-- Кожне замовлення = шапка (Orders) + позиції (OrderItems, ціна копіюється на момент замовлення)
-- + перший запис історії статусів «Нове» (OrderStatusHistory).
DECLARE @orderId INT;

-- №1: сьогодні, Максим Ткаченко, вулиця Анни Ахматової, 13 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c05-akhmatovoi13';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №2: сьогодні, Наталія Мельник, вулиця Анни Ахматової, 13 — 19 л × 1, 6 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c06-akhmatovoi13';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00), (@orderId, @productWater6, 2, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №3: сьогодні, Олена Коваленко, проспект Голосіївський, 76 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '09:00', '12:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c01-holosiivskyi76';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №4: сьогодні, ТОВ «Альфа-Дизайн», бульвар Лесі Українки, 26 — 19 л × 6, помпа × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '10:00', '17:00', N'Пропуск на рецепції' FROM #CustomerAddressKeys WHERE KeyName = N'c03-lesiukrainky26';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 6, 120.00), (@orderId, @productPump, 1, 250.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №5: сьогодні, Сергій Кравченко, проспект Академіка Палладіна, 20 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c07-palladina20';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №6: сьогодні, Юлія Олійник, проспект Академіка Палладіна, 20 — 6 л × 4
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c08-palladina20';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater6, 4, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №7: сьогодні, Кав'ярня «Зерно», вулиця Ярославська, 39 — 19 л × 4
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '08:00', '10:00', N'До відкриття кав''ярні' FROM #CustomerAddressKeys WHERE KeyName = N'c09-yaroslavska39';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 4, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №8: сьогодні, Дмитро Лисенко, вулиця Межигірська, 28 — 19 л × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c10-mezhyhirska28';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №9: сьогодні, Тетяна Савченко, проспект Володимира Івасюка, 8 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '18:00', '21:00', N'Після роботи' FROM #CustomerAddressKeys WHERE KeyName = N'c11-ivasiuka8';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №10: сьогодні, Віктор Руденко, вулиця Велика Васильківська, 72 — 19 л × 1, помпа × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c12-vvasylkivska72';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00), (@orderId, @productPump, 1, 250.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №11: сьогодні, Стоматологія «Усмішка», вулиця Богдана Хмельницького, 32 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '09:00', '18:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c14-khmelnytskoho32';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №12: сьогодні, Роман Гончаренко, вулиця Жилянська, 75 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c15-zhylianska75';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №13: сьогодні, Павло Литвиненко, проспект Повітряних Сил, 52 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c17-povitrianykh52';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №14: сьогодні, Ігор Бойко, Харківське шосе, 56 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c19-kharkivske56';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №15: сьогодні, Світлана Ткачук, вулиця Срібнокільська, 12 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '14:00', '18:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c20-sribnokilska12';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №16: сьогодні, ТОВ «Дніпро-Логістик», проспект Миколи Бажана, 8 — 19 л × 8
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '09:00', '13:00', N'Заїзд з двору, вантажна рампа' FROM #CustomerAddressKeys WHERE KeyName = N'c21-bazhana8';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 8, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №17: сьогодні, Олег Мороз, вулиця Миколи Закревського, 47 — 6 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c22-zakrevskoho47';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater6, 3, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №18: сьогодні, Марія Захарченко, вулиця Сержа Лифаря, 5 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c23-lyfaria5';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №19: сьогодні, Вадим Павленко, Русанівська набережна, 10 — 19 л × 1, 6 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c24-rusanivska10';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00), (@orderId, @productWater6, 2, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №20: сьогодні, Катерина Шевченко, вулиця Березняківська, 30 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c25-bereznakivska30';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №21: сьогодні, Ірина Бондар, вулиця Ревуцького, 7 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '17:00', '20:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c04-revutskoho7';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №22: сьогодні, Людмила Поліщук, Кловський узвіз, 7 — 19 л × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c16-klovskyi7';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №43: сьогодні, Артем (демо), вулиця Драгоманова, 6 — 6 л × 1. Легке, поруч зі складом, широке вікно —
-- тож завжди потрапляє в план, і при «Відправити кур'єрам» / «Доставлено» сповіщення приходять у демо-чат.
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @today, '10:00', '17:00', N'Демо Telegram-сповіщень' FROM #CustomerAddressKeys WHERE KeyName = N'demo-drahomanova6';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater6, 1, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №23: завтра, Олена Коваленко, вулиця Хрещатик, 22 — 19 л × 5
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, '09:00', '12:00', N'Офіс, 3 поверх' FROM #CustomerAddressKeys WHERE KeyName = N'c01-khreshchatyk22';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 5, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №24: завтра, Андрій Шевчук, проспект Оболонський, 22 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c02-obolonskyi22';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №25: завтра, Ірина Бондар, вулиця Олександра Кошиця, 7 — 19 л × 1, 6 л × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, N'Для батьків' FROM #CustomerAddressKeys WHERE KeyName = N'c04-koshytsia7';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00), (@orderId, @productWater6, 1, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №26: завтра, Сергій Кравченко, проспект Берестейський, 15 — 19 л × 4
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c07-beresteiskyi15';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 4, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №27: завтра, Кав'ярня «Зерно», вулиця Петра Сагайдачного, 25 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, '08:00', '10:00', N'До відкриття кав''ярні' FROM #CustomerAddressKeys WHERE KeyName = N'c09-sahaidachnoho25';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №28: завтра, Тетяна Савченко, вулиця Левка Лук'яненка, 18 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c11-lukianenka18';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №29: завтра, Віктор Руденко, вулиця Антоновича, 50 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c12-antonovycha50';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №30: завтра, Оксана Марченко, вулиця Саксаганського, 120 — 19 л × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c13-saksahanskoho120';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №31: завтра, Стоматологія «Усмішка», вулиця Січових Стрільців, 21 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c14-sichovykh21';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №32: завтра, Людмила Поліщук, вулиця Івана Мазепи, 3 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c16-mazepy3';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №33: завтра, Павло Литвиненко, вулиця Борщагівська, 154 — 19 л × 4
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c17-borshchahivska154';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 4, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №34: завтра, Анна Ковальчук, вулиця Велика Васильківська, 30 — 6 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c18-vvasylkivska30';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater6, 2, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №35: завтра, Ігор Бойко, вулиця Драгоманова, 6 — 19 л × 5, помпа × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, N'Нова точка — потрібні помпи' FROM #CustomerAddressKeys WHERE KeyName = N'c19-drahomanova6';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 5, 120.00), (@orderId, @productPump, 2, 250.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №36: завтра, Світлана Ткачук, вулиця Княжий Затон, 9 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c20-kniazhyizaton9';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №37: завтра, ТОВ «Дніпро-Логістик», Дніпровська набережна, 19 — 19 л × 6
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, '10:00', '16:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c21-dniprovska19';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 6, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №38: завтра, Олег Мороз, проспект Червоної Калини, 8 — 19 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c22-chervonoikalyny8';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 2, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №39: завтра, Марія Захарченко, проспект Воскресенський, 36 — 19 л × 3
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c23-voskresenskyi36';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 3, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №40: завтра, Вадим Павленко, Русанівський бульвар, 9 — 6 л × 2
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c24-rusanivskyibulv9';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater6, 2, 55.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №41: завтра, Катерина Шевченко, проспект Соборності, 15 — 19 л × 1
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, NULL, NULL, NULL FROM #CustomerAddressKeys WHERE KeyName = N'c25-sobornosti15';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 1, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

-- №42: завтра, Катерина Шевченко, вулиця Митрополита Андрея Шептицького, 4 — 19 л × 4
INSERT INTO Orders (BusinessId, CustomerAddressId, DeliveryDate, WindowFrom, WindowTo, Comment)
SELECT @businessId, CustomerAddressId, @tomorrow, '09:00', '13:00', NULL FROM #CustomerAddressKeys WHERE KeyName = N'c25-sheptytskoho4';
SET @orderId = SCOPE_IDENTITY();
INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice) VALUES (@orderId, @productWater19, 4, 120.00);
INSERT INTO OrderStatusHistory (OrderId, OrderStatusId, ChangedByUserId) VALUES (@orderId, @statusNew, @dispatcherId);

/* ------------------------- TELEGRAM-КАНАЛИ -------------------------
   kyivpasstrans — офіційні зміни руху Київпастрансу: майже всі пости про рух, тому фільтр не потрібен.
   kievreal1 — загальний новинний канал: у ШІ йдуть лише пости з ключовими словами (TelegramKeywords), решта — Skipped.
   LastMessageId = NULL — при першому читанні беремо лише останні пости зі сторінки (див. TelegramIngestService). */
INSERT INTO TelegramChannels (Username, Title, UseKeywordFilter) VALUES
 (N'kyivpasstrans', N'Зміни руху | Київпастранс', 0),
 (N'kievreal1',     N'Реальний Київ',              1);

/* ------------------- ДЕМО ДЛЯ ПЛАНУВАННЯ (етап 5) -------------------
   Щоб алгоритм на сьогоднішніх даних показав пояснення про світло і мости.
   Графіки відключень (джерело Demo) — для будинків, куди везуть важке на високі поверхи:
   - Харківське шосе, 56 (16 пов., 60 кг): світла немає 11:00–14:00 → зупинку ставлять поза цим часом;
   - проспект Голосіївський, 76 (15 пов., вікно 09:00–12:00): світла немає 08:00–12:00 →
     вікна зі світлом немає → «Не розміщено» з пропозицією на завтра (завтра світла немає лише 08:00–10:00);
   - вулиця Анни Ахматової, 13 (22 пов.): світло вимикають 16:00–20:00 → ліфт працюватиме, якщо приїхати раніше.
   Завтра: Голосіївський, 76, Княжий Затон, 9 і Дніпровська набережна, 19 — вимкнення зранку.
   Дорожні події (час у БД — UTC; київський день переводимо через AT TIME ZONE):
   - міст Метро: ремонт, перекрито (High, підтверджено) на сьогодні й завтра → об'їзд іншими мостами;
   - Дарницький міст: ДТП, одна смуга (Medium, підтверджено) сьогодні 07:00–20:00 → переїзд повільніший;
   - міст Патона: затор (Low, НЕ підтверджено) — алгоритм його ігнорує. */
DECLARE @kyivTodayStart DATETIME2 = CAST(CAST(@today AS DATETIME2) AT TIME ZONE 'FLE Standard Time' AT TIME ZONE 'UTC' AS DATETIME2);

INSERT INTO OutageSchedules (AddressId, OutageDate, OffFrom, OffTo, Source)
SELECT a.Id, v.OutageDate, v.OffFrom, v.OffTo, N'Demo'
FROM (VALUES
    (N'Харківське шосе',         N'56', @today,    CAST('11:00' AS TIME), CAST('14:00' AS TIME)),
    (N'проспект Голосіївський',  N'76', @today,    CAST('08:00' AS TIME), CAST('12:00' AS TIME)),
    (N'вулиця Анни Ахматової',   N'13', @today,    CAST('16:00' AS TIME), CAST('20:00' AS TIME)),
    (N'проспект Голосіївський',  N'76', @tomorrow, CAST('08:00' AS TIME), CAST('10:00' AS TIME)),
    (N'вулиця Княжий Затон',     N'9',  @tomorrow, CAST('09:00' AS TIME), CAST('12:00' AS TIME)),
    (N'Дніпровська набережна',   N'19', @tomorrow, CAST('10:00' AS TIME), CAST('13:00' AS TIME))
) AS v(Street, House, OutageDate, OffFrom, OffTo)
JOIN Addresses a ON a.Street = v.Street AND a.House = v.House;

INSERT INTO RoadEvents (RoadEventTypeId, KeyLocationId, LocationText, Direction, Severity, StartsAt, EndsAt, Status, ModeratedByUserId)
SELECT t.Id, k.Id, v.LocationText, v.Direction, v.Severity,
       DATEADD(MINUTE, v.FromMinute, @kyivTodayStart), DATEADD(MINUTE, v.ToMinute, @kyivTodayStart), v.Status,
       CASE WHEN v.Status = N'Confirmed' THEN @dispatcherId END
FROM (VALUES
    (N'repair',   N'міст Метро',      N'Міст Метро перекрито на ремонт покриття', NULL,                  N'High',   0,         2 * 24 * 60, N'Confirmed'),
    (N'accident', N'Дарницький міст', N'ДТП на Дарницькому мосту, рух однією смугою', N'на правий берег', N'Medium', 7 * 60,    20 * 60,     N'Confirmed'),
    (N'jam',      N'міст Патона',     N'Затор на мосту Патона',               NULL,                  N'Low',    8 * 60,    10 * 60,     N'New')
) AS v(TypeCode, Bridge, LocationText, Direction, Severity, FromMinute, ToMinute, Status)
JOIN RoadEventTypes t ON t.Code = v.TypeCode
JOIN KeyLocations k ON k.Name = v.Bridge;

/* ------------------ РЕГУЛЯРНІ ЗАМОВЛЕННЯ (етап 11) ------------------
   Шаблони, з яких фоновий сервіс щоранку створює замовлення на сьогодні (Source = Recurring).
   Початок — завтра, щоб не змінювати сьогоднішній демо-план; створити вручну можна на сторінці «Регулярні замовлення». */
DECLARE @recurringId INT;

-- Кав'ярня «Зерно»: пн, ср, пт до відкриття — 19 л × 3
INSERT INTO RecurringOrders (BusinessId, CustomerAddressId, Frequency, IntervalDays, WeekDays, StartDate, WindowFrom, WindowTo, Comment, IsActive)
SELECT @businessId, CustomerAddressId, N'WeekDays', NULL, N'1,3,5', @tomorrow, '08:00', '10:00', N'До відкриття кав''ярні', 1
FROM #CustomerAddressKeys WHERE KeyName = N'c09-sahaidachnoho25';
SET @recurringId = SCOPE_IDENTITY();
INSERT INTO RecurringOrderItems (RecurringOrderId, ProductId, Quantity) VALUES (@recurringId, @productWater19, 3);

-- ТОВ «Альфа-Дизайн»: щотижня — 19 л × 4 і помпа
INSERT INTO RecurringOrders (BusinessId, CustomerAddressId, Frequency, IntervalDays, WeekDays, StartDate, WindowFrom, WindowTo, Comment, IsActive)
SELECT @businessId, CustomerAddressId, N'Weekly', NULL, NULL, @tomorrow, '10:00', '17:00', N'Офіс, оплата за рахунком', 1
FROM #CustomerAddressKeys WHERE KeyName = N'c03-lesiukrainky26';
SET @recurringId = SCOPE_IDENTITY();
INSERT INTO RecurringOrderItems (RecurringOrderId, ProductId, Quantity) VALUES (@recurringId, @productWater19, 4), (@recurringId, @productPump, 1);

-- Ірина Бондар: кожні 10 днів — 6 л × 2 (на паузі: клієнтка у відпустці)
INSERT INTO RecurringOrders (BusinessId, CustomerAddressId, Frequency, IntervalDays, WeekDays, StartDate, WindowFrom, WindowTo, Comment, IsActive)
SELECT @businessId, CustomerAddressId, N'EveryNDays', 10, NULL, @tomorrow, NULL, NULL, NULL, 0
FROM #CustomerAddressKeys WHERE KeyName = N'c04-revutskoho7';
SET @recurringId = SCOPE_IDENTITY();
INSERT INTO RecurringOrderItems (RecurringOrderId, ProductId, Quantity) VALUES (@recurringId, @productWater6, 2);

DROP TABLE #CustomerAddressKeys;

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO

-- Короткий підсумок
SELECT (SELECT COUNT(*) FROM Users)     AS Users,
       (SELECT COUNT(*) FROM Couriers)  AS Couriers,
       (SELECT COUNT(*) FROM Addresses) AS Addresses,
       (SELECT COUNT(*) FROM Customers) AS Customers,
       (SELECT COUNT(*) FROM Orders)    AS Orders,
       (SELECT COUNT(*) FROM OutageSchedules) AS Outages,
       (SELECT COUNT(*) FROM RoadEvents) AS RoadEvents;
GO
