using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Reports;

namespace RouteUa.Application.Services.Reports;

// Маршрутний лист кур'єра (PDF) для кнопки «Друк» на «Плануванні».
public class RouteSheetService(IAppDbContext db, ICurrentUser currentUser, IRouteSheetPdf pdf)
{
    public async Task<ReportFile> Build(int routeId, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var route = await db.Routes
            .Include(r => r.RoutePlan).ThenInclude(p => p.Business)
            .Include(r => r.Courier)
            .Include(r => r.Vehicle)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Customer)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(r => r.Id == routeId && r.RoutePlan.BusinessId == businessId, cancellationToken)
            ?? throw new NotFoundException("Маршрут не знайдено.");

        var stops = route.RouteStops.OrderBy(s => s.Sequence).ToList();
        var addressIds = stops.Select(s => s.Order.CustomerAddress.AddressId).Distinct().ToList();
        var notes = (await db.AddressNotes
            .Where(n => n.BusinessId == businessId && addressIds.Contains(n.AddressId))
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new { n.AddressId, n.Text })
            .ToListAsync(cancellationToken))
            .GroupBy(n => n.AddressId).ToDictionary(g => g.Key, g => g.Take(3).Select(n => n.Text).ToList());

        var business = route.RoutePlan.Business;
        var sheetStops = stops.Select(s => ToSheetStop(s, notes.GetValueOrDefault(s.Order.CustomerAddress.AddressId) ?? [])).ToList();
        var links = GoogleMapsLinks.ForRoute(new GeoStop(business.DepotLatitude, business.DepotLongitude),
            Planning.PlanningQueryService.RoutePoints(route, new Application.Planning.GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude))
                .Select(p => new GeoStop((decimal)p.Latitude, (decimal)p.Longitude)).ToList());

        var sheet = new RouteSheet(business.Name, route.RoutePlan.PlanDate, route.Courier.FullName, route.Courier.Phone,
            route.Vehicle.Name, route.Vehicle.PlateNumber, business.DepotAddress, route.PlannedStart, route.PlannedEnd, route.PlannedKm,
            sheetStops.Sum(s => s.WeightKg), sheetStops, links, KyivClock.FromUtc(DateTime.UtcNow));
        var fileName = $"route-sheet-{route.RoutePlan.PlanDate:yyyy-MM-dd}-{route.Id}.pdf";
        return new ReportFile(pdf.Build(sheet), ReportExportService.PdfContentType, fileName);
    }

    private static RouteSheetStop ToSheetStop(Domain.Entities.RouteStop stop, List<string> notes)
    {
        var order = stop.Order;
        var place = order.CustomerAddress;
        var items = string.Join(", ", order.OrderItems.OrderBy(i => i.Id).Select(i => $"{i.Product.Name} × {i.Quantity}"));
        return new RouteSheetStop(stop.Sequence, order.Id, stop.PlannedArrival, $"{place.Address.Street}, {place.Address.House}",
            place.Entrance, place.Floor, place.Apartment, place.Customer.FullName, place.Customer.Phone, items,
            order.OrderItems.Sum(i => i.Quantity * i.Product.UnitWeightKg), order.WindowFrom, order.WindowTo,
            stop.NeedsLift, stop.NoPowerWarning, stop.ReloadBefore, order.Comment, notes);
    }
}
