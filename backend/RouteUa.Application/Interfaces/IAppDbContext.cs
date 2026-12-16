using Microsoft.EntityFrameworkCore;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Interfaces;

public interface IAppDbContext
{
    DbSet<Role> Roles { get; }
    DbSet<OrderStatus> OrderStatuses { get; }
    DbSet<VehicleType> VehicleTypes { get; }
    DbSet<RoadEventType> RoadEventTypes { get; }
    DbSet<KeyLocation> KeyLocations { get; }
    DbSet<TelegramChannel> TelegramChannels { get; }

    DbSet<Business> Businesses { get; }
    DbSet<User> Users { get; }
    DbSet<Courier> Couriers { get; }
    DbSet<CourierShift> CourierShifts { get; }
    DbSet<Vehicle> Vehicles { get; }
    DbSet<Product> Products { get; }

    DbSet<Customer> Customers { get; }
    DbSet<Address> Addresses { get; }
    DbSet<CustomerAddress> CustomerAddresses { get; }
    DbSet<AddressNote> AddressNotes { get; }

    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistories { get; }
    DbSet<RecurringOrder> RecurringOrders { get; }
    DbSet<RecurringOrderItem> RecurringOrderItems { get; }

    DbSet<RoutePlan> RoutePlans { get; }
    DbSet<Route> Routes { get; }
    DbSet<RouteStop> RouteStops { get; }
    DbSet<RouteExplanation> RouteExplanations { get; }
    DbSet<CourierPayout> CourierPayouts { get; }
    DbSet<CourierLocation> CourierLocations { get; }

    DbSet<OutageSchedule> OutageSchedules { get; }
    DbSet<OutageCheck> OutageChecks { get; }
    DbSet<TelegramPost> TelegramPosts { get; }
    DbSet<RoadEvent> RoadEvents { get; }

    DbSet<VwOrderCurrentStatus> VwOrderCurrentStatuses { get; }
    DbSet<VwOrderDetail> VwOrderDetails { get; }
    DbSet<VwPlanSaving> VwPlanSavings { get; }
    DbSet<VwCourierPayout> VwCourierPayouts { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // Забути всі незбережені зміни (потрібно, коли один рядок імпорту впав, а наступні мають зберегтися).
    void DiscardChanges();
}
