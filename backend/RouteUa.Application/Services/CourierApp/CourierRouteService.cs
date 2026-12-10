using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Couriers;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.CourierApp;

// «Мій маршрут на сьогодні» для застосунку кур'єра: зміна, машина, зупинки по порядку з усім потрібним на місці.
public class CourierRouteService(IAppDbContext db, ICurrentUser currentUser, IDistanceProvider distances)
{
    // Скільки останніх нотаток до адреси показувати.
    private const int NotesPerAddress = 10;

    public async Task<CourierTodayDto> GetToday(CancellationToken cancellationToken)
    {
        var courierId = CourierAccess.RequireCourierId(currentUser);
        var businessId = currentUser.GetBusinessId();
        var today = KyivClock.Today;
        var courier = await db.Couriers.FirstOrDefaultAsync(c => c.Id == courierId && c.BusinessId == businessId, cancellationToken)
                      ?? throw new NotFoundException("Кур'єра не знайдено.");
        var shift = await db.CourierShifts.FirstOrDefaultAsync(s => s.CourierId == courierId && s.ShiftDate == today, cancellationToken);
        var day = WorkingCouriers.DayOf(courier, shift);

        var route = await CourierAccess.FindTodayRoute(db, currentUser, cancellationToken);
        var routeDto = route == null ? null : await ToDto(route, cancellationToken);
        return new CourierTodayDto(today, courier.FullName, day.Start, day.End, day.IsWorking, routeDto);
    }

    // Лінія маршруту дорогами для міні-карти (склад → зупинки → склад). OSRM недоступний — прямі відрізки.
    public async Task<RouteLineDto> GetRouteLine(CancellationToken cancellationToken)
    {
        var route = await CourierAccess.FindTodayRoute(db, currentUser, cancellationToken)
                    ?? throw new NotFoundException("На сьогодні маршруту немає.");
        var business = route.RoutePlan.Business;
        var depot = new GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude);
        var points = new List<GeoPoint> { depot };
        points.AddRange(route.RouteStops.OrderBy(s => s.Sequence)
            .Select(s => s.Order.CustomerAddress.Address)
            .Select(a => new GeoPoint((double)a.Latitude, (double)a.Longitude)));
        points.Add(depot);

        var line = await distances.GetRouteLine(points, cancellationToken);
        return new RouteLineDto((line ?? points).Select(p => new[] { p.Latitude, p.Longitude }).ToList(), line != null);
    }

    private async Task<CourierRouteDto> ToDto(Route route, CancellationToken cancellationToken)
    {
        var stops = route.RouteStops.OrderBy(s => s.Sequence).ToList();
        var statuses = await CurrentOrderStatuses.Load(db, stops.Select(s => s.OrderId).ToList(), cancellationToken);
        var notes = await LoadNotes(route.RoutePlan.BusinessId, stops.Select(s => s.Order.CustomerAddress.AddressId).Distinct().ToList(), cancellationToken);

        // Телефон клієнта — лише для поточної і наступної незавершених зупинок.
        var withPhone = stops.Where(s => !StopTransitions.IsFinished(statuses.GetValueOrDefault(s.OrderId)?.Code))
            .Take(2).Select(s => s.Id).ToHashSet();

        var business = route.RoutePlan.Business;
        var failed = stops.Count(s => statuses.GetValueOrDefault(s.OrderId)?.Code == OrderStatusCodes.Failed);
        var payout = route.CourierPayout is { } p ? new CourierPayoutDto(p.Km, p.Hours, p.Deliveries, failed, p.Amount) : null;

        return new CourierRouteDto(route.Id, route.Vehicle.Name, route.Vehicle.PlateNumber,
            new DepotPointDto(business.DepotAddress, business.DepotLatitude, business.DepotLongitude),
            route.PlannedStart, route.PlannedEnd, route.PlannedKm, route.ActualStart, route.ActualEnd, payout,
            stops.Select(s => ToDto(s, statuses.GetValueOrDefault(s.OrderId), withPhone.Contains(s.Id),
                notes.GetValueOrDefault(s.Order.CustomerAddress.AddressId) ?? [])).ToList());
    }

    private static CourierStopDto ToDto(RouteStop stop, CurrentStatus? status, bool showPhone, List<AddressNoteDto> notes)
    {
        var order = stop.Order;
        var place = order.CustomerAddress;
        var statusCode = status?.Code ?? OrderStatusCodes.Planned;
        return new CourierStopDto(
            stop.Id, stop.Sequence, order.Id, statusCode,
            statusCode == OrderStatusCodes.Failed ? status?.Reason : null,
            place.AddressId, $"{place.Address.Street}, {place.Address.House}",
            place.Entrance, place.Floor, place.Apartment,
            place.Address.Latitude, place.Address.Longitude,
            place.Customer.FullName, showPhone ? place.Customer.Phone : null,
            order.WindowFrom, order.WindowTo,
            stop.PlannedArrival, stop.ActualArrival,
            order.OrderItems.Sum(i => i.Quantity * i.Product.UnitWeightKg),
            order.OrderItems.OrderBy(i => i.Id).Select(i => new CourierItemDto(i.Product.Name, i.Quantity)).ToList(),
            stop.NeedsLift, stop.NoPowerWarning, order.Comment, notes);
    }

    // Нотатки до адрес від усіх кур'єрів цього бізнесу (нові — першими).
    private async Task<Dictionary<int, List<AddressNoteDto>>> LoadNotes(int businessId, List<int> addressIds, CancellationToken cancellationToken)
    {
        var notes = await db.AddressNotes
            .Where(n => n.BusinessId == businessId && addressIds.Contains(n.AddressId))
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new { n.AddressId, n.Id, n.Text, CourierName = n.Courier != null ? n.Courier.FullName : null, n.CreatedAt })
            .ToListAsync(cancellationToken);
        return notes.GroupBy(n => n.AddressId).ToDictionary(
            g => g.Key,
            g => g.Take(NotesPerAddress)
                .Select(n => new AddressNoteDto(n.Id, n.Text, n.CourierName, DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc)))
                .ToList());
    }
}
