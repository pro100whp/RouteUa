using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.CourierApp;

// Спільне для сервісів застосунку кур'єра: хто кур'єр і де його маршрут на сьогодні.
// Кур'єр бачить ЛИШЕ свої маршрути: кожен запит фільтрується за CourierId з JWT і BusinessId.
public static class CourierAccess
{
    public static int RequireCourierId(ICurrentUser currentUser) => currentUser.CourierId
        ?? throw new ForbiddenException("Ця дія доступна лише кур'єрам (обліковий запис не прив'язано до кур'єра).");

    // Маршрути кур'єра з відправлених планів (чернетку кур'єр не бачить).
    public static IQueryable<Route> MyRoutes(IAppDbContext db, ICurrentUser currentUser)
    {
        var courierId = RequireCourierId(currentUser);
        var businessId = currentUser.GetBusinessId();
        return db.Routes.Where(r => r.CourierId == courierId
                                    && r.RoutePlan.BusinessId == businessId
                                    && r.RoutePlan.Status != PlanningService.DraftStatus);
    }

    // Маршрут на сьогодні (за київським часом) з усім, що треба показати кур'єру; null — маршруту немає.
    public static Task<Route?> FindTodayRoute(IAppDbContext db, ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        var today = KyivClock.Today;
        return MyRoutes(db, currentUser)
            .Where(r => r.RoutePlan.PlanDate == today)
            .OrderByDescending(r => r.RoutePlanId)
            .Include(r => r.Vehicle)
            .Include(r => r.CourierPayout)
            .Include(r => r.RoutePlan).ThenInclude(p => p.Business)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Customer)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

// Поточний статус замовлення = останній запис історії (Reason — напр. причина «Не вдалося»).
public record CurrentStatus(string Code, string? Reason, DateTime ChangedAt);

public static class CurrentOrderStatuses
{
    // Читаємо історію напряму (а не уявлення vw_OrderCurrentStatus), щоб те саме працювало і в тестах.
    public static async Task<Dictionary<int, CurrentStatus>> Load(IAppDbContext db, ICollection<int> orderIds, CancellationToken cancellationToken)
    {
        var rows = await db.OrderStatusHistories
            .Where(h => orderIds.Contains(h.OrderId))
            .Select(h => new { h.Id, h.OrderId, h.OrderStatus.Code, h.Reason, h.ChangedAt })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(h => h.OrderId)
            .Select(g => g.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id).First())
            .ToDictionary(h => h.OrderId, h => new CurrentStatus(h.Code, h.Reason, h.ChangedAt));
    }
}
