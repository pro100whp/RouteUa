using RouteUa.Application.Planning;

namespace RouteUa.Application.Interfaces;

// Якщо OSRM недоступний — оцінка по прямій (StraightLineDistances), планування не ламається.
public interface IDistanceProvider
{
    Task<TravelMatrix> GetMatrix(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);

    Task<List<GeoPoint>?> GetRouteLine(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);
}
