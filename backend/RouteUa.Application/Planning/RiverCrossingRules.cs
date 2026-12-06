namespace RouteUa.Application.Planning;

// Переїзди між берегами Дніпра і вплив дорожніх подій на мостах (розділ 7, крок 1).
// Для кожної пари точок на різних берегах:
//   1) базовий штраф — мости в Києві майже завжди завантажені;
//   2) визначаємо «звичний» міст — той, через який шлях найкоротший;
//   3) подія High на цьому мосту = міст закрито → об'їзд через найкращий відкритий міст (шлях довшає пропорційно);
//      Medium / Low — міст відкритий, але переїзд повільніший (множник часу).
public static class RiverCrossingRules
{
    public const double CrossingPenaltyMinutes = 5;
    public const double MediumSeverityMultiplier = 1.5;
    public const double LowSeverityMultiplier = 1.2;

    public static void Apply(TravelMatrix matrix, IReadOnlyList<GeoPoint> points, IReadOnlyList<string> banks, IReadOnlyList<BridgeStatus> bridges)
    {
        for (var i = 0; i < matrix.Size; i++)
        for (var j = 0; j < matrix.Size; j++)
        {
            if (i == j || banks[i] == banks[j]) continue;
            matrix.Minutes[i, j] += CrossingPenaltyMinutes;
            if (bridges.Count > 0) ApplyBridgeEvents(matrix, i, j, points[i], points[j], bridges);
        }
    }

    private static void ApplyBridgeEvents(TravelMatrix matrix, int i, int j, GeoPoint from, GeoPoint to, IReadOnlyList<BridgeStatus> bridges)
    {
        var usual = NearestBridge(from, to, bridges);
        if (usual.Severity == null) return;

        if (usual.Severity != "High")
        {
            matrix.Minutes[i, j] *= Multiplier(usual.Severity);
            matrix.Notes[i, j] = $"{usual.Name}: {usual.EventDescription} — переїзд повільніший (×{Multiplier(usual.Severity):0.#})";
            return;
        }

        var open = bridges.Where(b => b.Severity != "High").ToList();
        if (open.Count == 0)
        {
            matrix.Minutes[i, j] = double.PositiveInfinity;
            matrix.Notes[i, j] = "усі мости закрито — переїзду між берегами немає";
            return;
        }

        // Об'їзд: шлях через інший міст довший у стільки ж разів, у скільки довша ламана «звідки → міст → куди».
        var detour = NearestBridge(from, to, open);
        var factor = PathKm(from, to, detour) / PathKm(from, to, usual);
        matrix.Km[i, j] *= factor;
        matrix.Minutes[i, j] *= factor * Multiplier(detour.Severity);
        matrix.Notes[i, j] = $"{usual.Name} перекрито ({usual.EventDescription}) — об'їзд через {detour.Name}";
    }

    // Міст, через який шлях «звідки → міст → куди» найкоротший.
    public static BridgeStatus NearestBridge(GeoPoint from, GeoPoint to, IEnumerable<BridgeStatus> bridges) =>
        bridges.MinBy(b => PathKm(from, to, b))!;

    private static double PathKm(GeoPoint from, GeoPoint to, BridgeStatus bridge) =>
        StraightLineDistances.HaversineKm(from, bridge.Location) + StraightLineDistances.HaversineKm(bridge.Location, to);

    private static double Multiplier(string? severity) => severity switch
    {
        "Medium" => MediumSeverityMultiplier,
        "Low" => LowSeverityMultiplier,
        _ => 1,
    };
}
