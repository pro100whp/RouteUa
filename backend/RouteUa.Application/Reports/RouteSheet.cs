using System.Globalization;

namespace RouteUa.Application.Reports;

// Маршрутний лист кур'єра (PDF з «Планування»): зупинки по порядку з усім потрібним і QR-коди маршруту.
public record RouteSheet(
    string BusinessName,
    DateOnly Date,
    string CourierName,
    string CourierPhone,
    string VehicleName,
    string? VehiclePlate,
    string DepotAddress,
    DateTime? PlannedStart,
    DateTime? PlannedEnd,
    decimal? PlannedKm,
    decimal TotalWeightKg,
    List<RouteSheetStop> Stops,
    List<MapsLink> MapsLinks,
    DateTime GeneratedAtKyiv);

public record RouteSheetStop(
    int Sequence,
    int OrderId,
    DateTime? PlannedArrival,
    string Address,
    string? Entrance,
    int Floor,
    string? Apartment,
    string CustomerName,
    string CustomerPhone,
    string Items,
    decimal WeightKg,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    bool NeedsLift,
    bool NoPower,
    bool ReloadBefore,          // перед зупинкою — на склад за новою партією
    string? Comment,
    List<string> Notes);

public record GeoStop(decimal Latitude, decimal Longitude);

// Посилання Google Maps на частину маршруту (для QR-коду).
public record MapsLink(string Label, string Url);

// Посилання на маршрут у Google Maps. В одне посилання вміщується не більше 9 проміжних точок,
// тому довгий маршрут ділимо на частини: склад → зупинки 1–9, зупинка 9 → 10–18 … → склад.
public static class GoogleMapsLinks
{
    public const int MaxWaypoints = 9;

    public static List<MapsLink> ForRoute(GeoStop depot, IReadOnlyList<GeoStop> stops)
    {
        var points = new List<GeoStop> { depot };
        points.AddRange(stops);
        points.Add(depot);

        var links = new List<MapsLink>();
        var legsPerLink = MaxWaypoints + 1;
        for (var start = 0; start < points.Count - 1; start += legsPerLink)
        {
            var end = Math.Min(start + legsPerLink, points.Count - 1);
            var part = points.GetRange(start, end - start + 1);
            var firstStop = Math.Max(start, 1);
            var lastStop = Math.Min(end, stops.Count);
            var label = links.Count == 0 && end == points.Count - 1
                ? "Увесь маршрут"
                : firstStop <= lastStop ? $"Зупинки {firstStop}–{lastStop}" : "Повернення на склад";
            links.Add(new MapsLink(label, Url(part)));
        }
        return links;
    }

    private static string Url(List<GeoStop> part)
    {
        var url = $"https://www.google.com/maps/dir/?api=1&origin={Point(part[0])}&destination={Point(part[^1])}&travelmode=driving";
        if (part.Count > 2) url += "&waypoints=" + string.Join("%7C", part.Skip(1).Take(part.Count - 2).Select(Point));
        return url;
    }

    private static string Point(GeoStop p) =>
        $"{p.Latitude.ToString("0.######", CultureInfo.InvariantCulture)},{p.Longitude.ToString("0.######", CultureInfo.InvariantCulture)}";
}
