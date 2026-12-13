using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Couriers;
using RouteUa.Application.Dtos.Tracking;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Constants;

namespace RouteUa.Application.Services.Tracking;

// Сторінка замовлення для клієнта: /t/{токен}, без входу (дані — див. TrackingDto).
public class TrackingService(IAppDbContext db)
{
    public const int EtaMarginMinutes = 15;

    public async Task<TrackingDto> Get(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 40) throw new NotFoundException("Замовлення не знайдено.");
        var order = await db.Orders.Include(o => o.Business)
                        .FirstOrDefaultAsync(o => o.TrackingToken == token, cancellationToken)
                    ?? throw new NotFoundException("Замовлення не знайдено. Перевірте посилання.");

        var status = (await CurrentOrderStatuses.Load(db, [order.Id], cancellationToken)).GetValueOrDefault(order.Id);
        var statusCode = status?.Code ?? OrderStatusCodes.New;
        var statusName = await db.OrderStatuses.Where(s => s.Code == statusCode).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken) ?? statusCode;

        // Зупинка з відправленого плану (чернетка клієнту не цікава — вона ще може змінитися).
        var stop = await db.RouteStops
            .Where(s => s.OrderId == order.Id && s.Route.RoutePlan.Status != PlanningService.DraftStatus)
            .OrderByDescending(s => s.Id)
            .Include(s => s.Route).ThenInclude(r => r.Courier)
            .Include(s => s.Route).ThenInclude(r => r.RouteStops)
            .FirstOrDefaultAsync(cancellationToken);

        TimeOnly? etaFrom = null, etaTo = null;
        int? stopsBefore = null;
        var finished = StopTransitions.IsFinished(statusCode);
        if (stop?.PlannedArrival is { } eta && !finished)
        {
            etaFrom = TimeOnly.FromDateTime(eta.AddMinutes(-EtaMarginMinutes));
            etaTo = TimeOnly.FromDateTime(eta.AddMinutes(EtaMarginMinutes));
            var earlier = stop.Route.RouteStops.Where(s => s.Sequence < stop.Sequence).Select(s => s.OrderId).ToList();
            var statuses = await CurrentOrderStatuses.Load(db, earlier, cancellationToken);
            stopsBefore = earlier.Count(id => !StopTransitions.IsFinished(statuses.GetValueOrDefault(id)?.Code));
        }

        DateOnly? nextAttempt = statusCode == OrderStatusCodes.Failed
            ? await db.Orders.Where(o => o.RetryOfOrderId == order.Id).Select(o => (DateOnly?)o.DeliveryDate).FirstOrDefaultAsync(cancellationToken)
            : null;

        return new TrackingDto(order.Id, order.Business.Name, order.Business.Phone, order.DeliveryDate, statusCode, statusName,
            stop?.Route.Courier.FullName, etaFrom, etaTo, stopsBefore,
            statusCode == OrderStatusCodes.Delivered ? stop?.ActualArrival : null, nextAttempt);
    }
}
