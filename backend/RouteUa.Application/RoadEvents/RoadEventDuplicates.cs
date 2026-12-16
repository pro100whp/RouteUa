using RouteUa.Domain.Constants;

namespace RouteUa.Application.RoadEvents;

public record RoadEventRef(int Id, int? KeyLocationId, string LocationText, string TypeCode, DateTime StartsAt, string Status);

// Кілька каналів часто пишуть про одне ДТП — диспетчер має бачити одну подію, а не п'ять.
public static class RoadEventDuplicates
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    public static RoadEventRef? Find(int? keyLocationId, string locationText, string typeCode, DateTime startsAt, IEnumerable<RoadEventRef> existing) =>
        existing
            .Where(e => e.Status != RoadEventStatuses.Rejected && e.TypeCode == typeCode
                        && (e.StartsAt - startsAt).Duration() <= Window
                        && SameObject(keyLocationId, locationText, e))
            .OrderBy(e => (e.StartsAt - startsAt).Duration())
            .FirstOrDefault();

    private static bool SameObject(int? keyLocationId, string locationText, RoadEventRef other) =>
        keyLocationId != null
            ? other.KeyLocationId == keyLocationId
            : other.KeyLocationId == null && string.Equals(locationText.Trim(), other.LocationText.Trim(), StringComparison.OrdinalIgnoreCase);
}
