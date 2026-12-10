using RouteUa.Domain.Entities;

namespace RouteUa.Tests.TestHelpers;

// Мінімальні демо-дані для тестів: 2 бізнеси (щоб перевіряти, що чужі дані не видно), ролі, користувачі.
public static class TestData
{
    public const int BusinessA = 1;
    public const int BusinessB = 2;

    public static TestDbContext CreateDb()
    {
        var db = new TestDbContext();
        db.Roles.AddRange(
            new Role { Id = 1, Code = "PlatformAdmin", Name = "Адмін" },
            new Role { Id = 2, Code = "Owner", Name = "Власник" },
            new Role { Id = 3, Code = "Dispatcher", Name = "Диспетчер" },
            new Role { Id = 4, Code = "Courier", Name = "Кур'єр" });
        db.Businesses.AddRange(
            new Business { Id = BusinessA, Name = "Чиста вода", DepotAddress = "Склад А", BalanceMode = "Balanced", IsActive = true },
            new Business { Id = BusinessB, Name = "Інша вода", DepotAddress = "Склад Б", BalanceMode = "Balanced", IsActive = true });
        db.Users.AddRange(
            new User { Id = 1, BusinessId = BusinessA, RoleId = 2, Login = "owner", PasswordHash = "hash:Demo123!", FullName = "Власник А", IsActive = true },
            new User { Id = 2, BusinessId = BusinessA, RoleId = 4, Login = "courier1", PasswordHash = "hash:Demo123!", FullName = "Олег", IsActive = true },
            new User { Id = 3, BusinessId = BusinessA, RoleId = 3, Login = "blocked", PasswordHash = "hash:Demo123!", FullName = "Вимкнений", IsActive = false },
            new User { Id = 4, BusinessId = null, RoleId = 1, Login = "admin", PasswordHash = "hash:Demo123!", FullName = "Адмін", IsActive = true });
        db.Couriers.Add(new Courier { Id = 10, BusinessId = BusinessA, UserId = 2, FullName = "Олег", Phone = "+380670000001", IsActive = true });
        AddOrderData(db);
        db.SaveChanges();
        return db;
    }

    // Id даних для тестів замовлень і клієнтів.
    public const int ProductWaterA = 1;
    public const int ProductWaterB = 2;
    public const int CustomerA = 1;
    public const int CustomerB = 2;
    public const int CustomerAddressA = 1;
    public const int CustomerAddressB = 2;
    public const int OrderA = 1;
    public const int OrderB = 2;

    // Статуси, товари, клієнти й по одному замовленню в кожному з двох бізнесів.
    private static void AddOrderData(TestDbContext db)
    {
        db.OrderStatuses.AddRange(
            new OrderStatus { Id = 1, Code = "New", Name = "Нове" },
            new OrderStatus { Id = 2, Code = "Planned", Name = "Заплановане" },
            new OrderStatus { Id = 3, Code = "InDelivery", Name = "В дорозі" },
            new OrderStatus { Id = 4, Code = "Delivered", Name = "Доставлено", IsFinal = true },
            new OrderStatus { Id = 6, Code = "Cancelled", Name = "Скасоване", IsFinal = true },
            new OrderStatus { Id = 7, Code = "Arrived", Name = "На місці" });
        db.Products.AddRange(
            new Product { Id = ProductWaterA, BusinessId = BusinessA, Name = "Вода 19 л", UnitWeightKg = 20, Price = 120, IsActive = true },
            new Product { Id = ProductWaterB, BusinessId = BusinessB, Name = "Вода 19 л", UnitWeightKg = 20, Price = 99, IsActive = true });
        db.Addresses.Add(new Address { Id = 1, City = "Київ", Street = "вулиця Хрещатик", House = "22", Latitude = 50.45m, Longitude = 30.52m, Floors = 7, HasLift = true, RiverBank = "Right" });
        db.Customers.AddRange(
            new Customer { Id = CustomerA, BusinessId = BusinessA, FullName = "Клієнт А", Phone = "+380501110001" },
            new Customer { Id = CustomerB, BusinessId = BusinessB, FullName = "Клієнт Б", Phone = "+380501110002" });
        db.CustomerAddresses.AddRange(
            new CustomerAddress { Id = CustomerAddressA, CustomerId = CustomerA, AddressId = 1, Floor = 3, Apartment = "5", IsDefault = true },
            new CustomerAddress { Id = CustomerAddressB, CustomerId = CustomerB, AddressId = 1, Floor = 4, Apartment = "9", IsDefault = true });

        var tomorrow = Application.Services.KyivClock.Today.AddDays(1);
        db.Orders.AddRange(
            new Order { Id = OrderA, BusinessId = BusinessA, CustomerAddressId = CustomerAddressA, DeliveryDate = tomorrow, Source = "Manual" },
            new Order { Id = OrderB, BusinessId = BusinessB, CustomerAddressId = CustomerAddressB, DeliveryDate = tomorrow, Source = "Manual" });
        db.OrderItems.AddRange(
            new OrderItem { Id = 1, OrderId = OrderA, ProductId = ProductWaterA, Quantity = 2, UnitPrice = 100 }, // стара ціна
            new OrderItem { Id = 2, OrderId = OrderB, ProductId = ProductWaterB, Quantity = 1, UnitPrice = 99 });
        db.OrderStatusHistories.AddRange(
            new OrderStatusHistory { Id = 1, OrderId = OrderA, OrderStatusId = 1, ChangedAt = DateTime.UtcNow.AddHours(-1) },
            new OrderStatusHistory { Id = 2, OrderId = OrderB, OrderStatusId = 1, ChangedAt = DateTime.UtcNow.AddHours(-1) });
    }
}
