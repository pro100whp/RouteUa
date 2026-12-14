using Microsoft.EntityFrameworkCore;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Interfaces;

// Доступ до БД для бізнес-логіки. Сервіси Application працюють лише з цим інтерфейсом,
// а реалізацію (AppDbContext, EF Core) дає Infrastructure. Так сервіси не залежать
// від конкретної БД, а в тестах контекст можна підмінити.
public interface IAppDbContext
{
    // --- Довідники ---
    DbSet<Role> Roles { get; }
    DbSet<OrderStatus> OrderStatuses { get; }
    DbSet<VehicleType> VehicleTypes { get; }
    DbSet<RoadEventType> RoadEventTypes { get; }
    DbSet<KeyLocation> KeyLocations { get; }
    DbSet<TelegramChannel> TelegramChannels { get; }

    // --- Бізнес і люди ---
    DbSet<Business> Businesses { get; }
    DbSet<User> Users { get; }
    DbSet<Courier> Couriers { get; }
    DbSet<CourierShift> CourierShifts { get; }
    DbSet<Vehicle> Vehicles { get; }
    DbSet<Product> Products { get; }

    // --- Клієнти й адреси ---
    DbSet<Customer> Customers { get; }
    DbSet<Address> Addresses { get; }
    DbSet<CustomerAddress> CustomerAddresses { get; }
    DbSet<AddressNote> AddressNotes { get; }

    // --- Замовлення ---
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistories { get; }
    DbSet<RecurringOrder> RecurringOrders { get; }
    DbSet<RecurringOrderItem> RecurringOrderItems { get; }

    // --- Маршрути ---
    DbSet<RoutePlan> RoutePlans { get; }
    DbSet<Route> Routes { get; }
    DbSet<RouteStop> RouteStops { get; }
    DbSet<RouteExplanation> RouteExplanations { get; }
    DbSet<CourierPayout> CourierPayouts { get; }
    DbSet<CourierLocation> CourierLocations { get; }

    // --- Світло, події, Telegram ---
    DbSet<OutageSchedule> OutageSchedules { get; }
    DbSet<OutageCheck> OutageChecks { get; }
    DbSet<TelegramPost> TelegramPosts { get; }
    DbSet<RoadEvent> RoadEvents { get; }

    // --- Уявлення (views) — лише для читання ---
    DbSet<VwOrderCurrentStatus> VwOrderCurrentStatuses { get; }
    DbSet<VwOrderDetail> VwOrderDetails { get; }
    DbSet<VwPlanSaving> VwPlanSavings { get; }
    DbSet<VwCourierPayout> VwCourierPayouts { get; }

    // Зберегти всі зміни в БД одним викликом.
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // Забути всі незбережені зміни (потрібно, коли один рядок імпорту впав, а наступні мають зберегтися).
    void DiscardChanges();
}
