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
            new Business { Id = BusinessA, Name = "Чиста вода", DepotAddress = "Склад А", IsActive = true },
            new Business { Id = BusinessB, Name = "Інша вода", DepotAddress = "Склад Б", IsActive = true });
        db.Users.AddRange(
            new User { Id = 1, BusinessId = BusinessA, RoleId = 2, Login = "owner", PasswordHash = "hash:Demo123!", FullName = "Власник А", IsActive = true },
            new User { Id = 2, BusinessId = BusinessA, RoleId = 4, Login = "oleh", PasswordHash = "hash:Demo123!", FullName = "Олег", IsActive = true },
            new User { Id = 3, BusinessId = BusinessA, RoleId = 3, Login = "blocked", PasswordHash = "hash:Demo123!", FullName = "Вимкнений", IsActive = false },
            new User { Id = 4, BusinessId = null, RoleId = 1, Login = "admin", PasswordHash = "hash:Demo123!", FullName = "Адмін", IsActive = true });
        db.Couriers.Add(new Courier { Id = 10, BusinessId = BusinessA, UserId = 2, FullName = "Олег", Phone = "+380670000001", IsActive = true });
        db.SaveChanges();
        return db;
    }
}
