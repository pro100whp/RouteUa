using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Planning;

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
