using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Planning;

// Матриця відстаней для плану: OSRM (або оцінка по прямій) + штрафи за переїзд через Дніпро і події на мостах.
// Точки: 0 — склад, далі зупинки в порядку їхніх індексів (Stop.Index = 1..N).
public static class PlanningMatrix
{
    public static async Task<TravelMatrix> Build(IDistanceProvider distances, GeoPoint depot, IReadOnlyList<PlanningStop> stops,
        IReadOnlyList<BridgeStatus> bridges, CancellationToken cancellationToken)
    {
        var ordered = stops.OrderBy(s => s.Index).ToList();
        var points = new List<GeoPoint> { depot };
        points.AddRange(ordered.Select(s => s.Location));
        var banks = new List<string> { RiverBankDetector.Detect(depot.Latitude, depot.Longitude) };
        banks.AddRange(ordered.Select(s => s.RiverBank));

        var matrix = await distances.GetMatrix(points, cancellationToken);
        RiverCrossingRules.Apply(matrix, points, banks, bridges);
        return matrix;
    }
}
