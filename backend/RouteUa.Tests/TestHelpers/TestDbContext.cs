using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Entities;

namespace RouteUa.Tests.TestHelpers;

// БД у пам'яті для тестів сервісів: реалізує той самий IAppDbContext, що й справжній AppDbContext,
// але без SQL Server. Кожен тест отримує нову порожню БД (унікальна назва).
public class TestDbContext : DbContext, IAppDbContext
{
    public TestDbContext() : base(new DbContextOptionsBuilder<TestDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options)
    {
    }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<OrderStatus> OrderStatuses => Set<OrderStatus>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<RoadEventType> RoadEventTypes => Set<RoadEventType>();
    public DbSet<KeyLocation> KeyLocations => Set<KeyLocation>();
    public DbSet<TelegramChannel> TelegramChannels => Set<TelegramChannel>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Courier> Couriers => Set<Courier>();
    public DbSet<CourierShift> CourierShifts => Set<CourierShift>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<AddressNote> AddressNotes => Set<AddressNote>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<RecurringOrder> RecurringOrders => Set<RecurringOrder>();
    public DbSet<RecurringOrderItem> RecurringOrderItems => Set<RecurringOrderItem>();
    public DbSet<RoutePlan> RoutePlans => Set<RoutePlan>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<RouteStop> RouteStops => Set<RouteStop>();
    public DbSet<RouteExplanation> RouteExplanations => Set<RouteExplanation>();
    public DbSet<CourierPayout> CourierPayouts => Set<CourierPayout>();
    public DbSet<CourierLocation> CourierLocations => Set<CourierLocation>();
    public DbSet<OutageSchedule> OutageSchedules => Set<OutageSchedule>();
    public DbSet<OutageCheck> OutageChecks => Set<OutageCheck>();
    public DbSet<TelegramPost> TelegramPosts => Set<TelegramPost>();
    public DbSet<RoadEvent> RoadEvents => Set<RoadEvent>();
    public DbSet<VwOrderCurrentStatus> VwOrderCurrentStatuses => Set<VwOrderCurrentStatus>();
    public DbSet<VwOrderDetail> VwOrderDetails => Set<VwOrderDetail>();
    public DbSet<VwPlanSaving> VwPlanSavings => Set<VwPlanSaving>();
    public DbSet<VwCourierPayout> VwCourierPayouts => Set<VwCourierPayout>();

    public void DiscardChanges() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Уявлення не мають первинного ключа (як і в AppDbContext).
        modelBuilder.Entity<VwOrderCurrentStatus>().HasNoKey();
        modelBuilder.Entity<VwOrderDetail>().HasNoKey();
        modelBuilder.Entity<VwPlanSaving>().HasNoKey();
        modelBuilder.Entity<VwCourierPayout>().HasNoKey();
        modelBuilder.Entity<OutageCheck>().HasKey(c => new { c.AddressId, c.OutageDate });
        // Зв'язок 1:1 користувач — кур'єр (у справжній БД — через унікальний індекс на Couriers.UserId).
        modelBuilder.Entity<Courier>().HasOne(c => c.User).WithOne(u => u.Courier).HasForeignKey<Courier>(c => c.UserId);
        // У CourierPayouts зв'язок 1:1 з маршрутом.
        modelBuilder.Entity<CourierPayout>().HasOne(p => p.Route).WithOne(r => r.CourierPayout).HasForeignKey<CourierPayout>(p => p.RouteId);
        // Повторна спроба посилається на невдале замовлення (зв'язок замовлення із самим собою).
        modelBuilder.Entity<Order>().HasOne(o => o.RetryOfOrder).WithMany(o => o.InverseRetryOfOrder).HasForeignKey(o => o.RetryOfOrderId);
    }
}
