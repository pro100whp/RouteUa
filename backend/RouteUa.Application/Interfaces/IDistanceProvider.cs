using RouteUa.Application.Planning;

namespace RouteUa.Application.Interfaces;

// Відстані й час у дорозі між точками. Реалізація (Infrastructure) — OSRM з таймаутом;
// якщо сервіс недоступний, повертає оцінку по прямій (StraightLineDistances) — планування не ламається.
public interface IDistanceProvider
{
    Task<TravelMatrix> GetMatrix(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);

    // Лінія маршруту дорогами для карти (точки по порядку). null — сервіс недоступний, фронт малює прямі.
    Task<List<GeoPoint>?> GetRouteLine(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken);
}
