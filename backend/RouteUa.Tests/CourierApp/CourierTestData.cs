using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Application.Services.Notifications;
using RouteUa.Application.Services.Orders;
using RouteUa.Domain.Entities;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.CourierApp;

// Дані для тестів застосунку кур'єра: відправлений план на сьогодні з двома маршрутами одного бізнесу.
// Олег (кур'єр 10): зупинки 1001, 1002 (адреса 1). Тарас (кур'єр 11): зупинка 2001 (адреса 2).
public static class CourierTestData
{
    public const int Oleh = 10;
    public const int Taras = 11;
    public const int OlehRoute = 100;
    public const int TarasRoute = 200;
    public const int OlehStop1 = 1001;
    public const int OlehStop2 = 1002;
    public const int TarasStop = 2001;
    public const int OlehAddress = 1;
    public const int TarasAddress = 2;
    public const int PlanId = 50;

    // Тариф: 8 грн/км, 25 грн за доставку, 50 грн/год.
    public static TestDbContext CreateDb()
    {
        var db = TestData.CreateDb();
        var today = KyivClock.Today;
        var business = db.Businesses.Find(TestData.BusinessA)!;
        business.RatePerKm = 8;
        business.RatePerDelivery = 25;
        business.RatePerHour = 50;

        db.OrderStatuses.Add(new OrderStatus { Id = 5, Code = "Failed", Name = "Не вдалося" });
        db.Users.Add(new User { Id = 5, BusinessId = TestData.BusinessA, RoleId = 4, Login = "courier2", PasswordHash = "hash:Demo123!", FullName = "Тарас", IsActive = true });
        db.Couriers.Add(new Domain.Entities.Courier { Id = Taras, BusinessId = TestData.BusinessA, UserId = 5, FullName = "Тарас", Phone = "+380670000002", IsActive = true });
        db.VehicleTypes.Add(new VehicleType { Id = 1, Name = "Бус" });
        db.Vehicles.Add(new Vehicle { Id = 1, BusinessId = TestData.BusinessA, VehicleTypeId = 1, Name = "Бус", CapacityKg = 1000, CapacitySeats = 50, IsActive = true });
        db.Addresses.Add(new Address { Id = TarasAddress, City = "Київ", Street = "вулиця Велика Васильківська", House = "10", Latitude = 50.43m, Longitude = 30.51m, Floors = 9, HasLift = true });
        db.CustomerAddresses.Add(new CustomerAddress { Id = 3, CustomerId = TestData.CustomerA, AddressId = TarasAddress, Floor = 2, Apartment = "7" });

        AddOrder(db, 101, TestData.CustomerAddressA, today);
        AddOrder(db, 102, TestData.CustomerAddressA, today);
        AddOrder(db, 103, 3, today);

        var at = (int hour, int minute) => today.ToDateTime(new TimeOnly(hour, minute));
        db.RoutePlans.Add(new RoutePlan { Id = PlanId, BusinessId = TestData.BusinessA, PlanDate = today, Status = "Dispatched", CreatedByUserId = 1, CreatedAt = DateTime.UtcNow });
        db.Routes.AddRange(
            new Route { Id = OlehRoute, RoutePlanId = PlanId, CourierId = Oleh, VehicleId = 1, PlannedStart = at(9, 0), PlannedEnd = at(10, 40), PlannedKm = 20 },
            new Route { Id = TarasRoute, RoutePlanId = PlanId, CourierId = Taras, VehicleId = 1, PlannedStart = at(9, 0), PlannedEnd = at(10, 0), PlannedKm = 10 });
        db.RouteStops.AddRange(
            new RouteStop { Id = OlehStop1, RouteId = OlehRoute, OrderId = 101, Sequence = 1, PlannedArrival = at(9, 30), ServiceMinutes = 10 },
            new RouteStop { Id = OlehStop2, RouteId = OlehRoute, OrderId = 102, Sequence = 2, PlannedArrival = at(10, 0), ServiceMinutes = 10, NeedsLift = true },
            new RouteStop { Id = TarasStop, RouteId = TarasRoute, OrderId = 103, Sequence = 1, PlannedArrival = at(9, 30), ServiceMinutes = 10 });
        db.SaveChanges();
        return db;
    }

    // Замовлення на сьогодні: 1 бутель 19 л, у історії «Нове» → «Заплановане» (5 год тому).
    private static void AddOrder(TestDbContext db, int id, int customerAddressId, DateOnly date)
    {
        db.Orders.Add(new Order { Id = id, BusinessId = TestData.BusinessA, CustomerAddressId = customerAddressId, DeliveryDate = date, Source = "Manual" });
        db.OrderItems.Add(new OrderItem { Id = id, OrderId = id, ProductId = TestData.ProductWaterA, Quantity = 1, UnitPrice = 120 });
        db.OrderStatusHistories.AddRange(
            new OrderStatusHistory { OrderId = id, OrderStatusId = 1, ChangedAt = DateTime.UtcNow.AddHours(-6) },
            new OrderStatusHistory { OrderId = id, OrderStatusId = 2, ChangedAt = DateTime.UtcNow.AddHours(-5) });
    }

    public static FakeCurrentUser AsCourier(int courierId) => new()
    {
        UserId = courierId == Oleh ? 2 : 5, Role = "Courier", BusinessId = TestData.BusinessA, CourierId = courierId,
    };

    // Сервіси застосунку кур'єра від імені вказаного користувача.
    // sender — куди «надсилаються» сповіщення клієнтам (за замовчуванням — як Telegram: лише прив'язаним клієнтам).
    public static (CourierRouteService Route, CourierStopService Stops, CourierActivityService Activity) ServicesFor(
        TestDbContext db, ICurrentUser user, FakeNotificationSender? sender = null)
    {
        var route = new CourierRouteService(db, user, new NoRoadsDistanceProvider());
        var notifier = new CustomerNotifier(db, sender ?? new FakeNotificationSender(), new AppLinks("http://test"));
        return (route, new CourierStopService(db, user, route, new OrderRetryService(db), notifier), new CourierActivityService(db, user));
    }
}

// OSRM у тестах не потрібен: лінії маршруту немає — сервіс віддає прямі відрізки.
public class NoRoadsDistanceProvider : IDistanceProvider
{
    public Task<TravelMatrix> GetMatrix(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<List<GeoPoint>?> GetRouteLine(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken) =>
        Task.FromResult<List<GeoPoint>?>(null);
}
