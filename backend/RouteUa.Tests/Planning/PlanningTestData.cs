using RouteUa.Application.Planning;

namespace RouteUa.Tests.Planning;

// Будівельники вхідних даних для тестів алгоритму: замовлення, кур'єри, матриці відстаней.
internal static class PlanningTestData
{
    public static readonly GeoPoint Depot = new(50.429481, 30.664908);          // склад з seed (лівий берег)
    public static readonly PlanningSettings Settings = new(LiftFloorThreshold: 5, LiftWeightThresholdKg: 10);
    public static readonly TimeOnly Nine = new(9, 0);
    public static readonly TimeOnly Six = new(18, 0);

    public static PlanningOrder Order(int id, int addressId = 0, decimal kg = 20, int seats = 1, int floor = 1, bool hasLift = false,
        TimeOnly? from = null, TimeOnly? to = null, GeoPoint? location = null, string bank = "Left", params TimeRange[] outages) =>
        new(id, addressId == 0 ? id : addressId, $"вулиця Тестова, {id}", location ?? new GeoPoint(50.43, 30.6), bank,
            floor, hasLift, kg, seats, from, to, outages);

    public static PlanningCourier Courier(int id, decimal kg = 1000, int seats = 50, string? name = null, TimeOnly? start = null, TimeOnly? end = null) =>
        new(id, name ?? $"Кур'єр {id}", id, $"Авто {id}", kg, seats, start ?? Nine, end ?? Six);

    public static PlanningStop Stop(int index, params PlanningOrder[] orders) => new(index, orders.ToList());

    // Матриця з однаковим часом між усіма різними точками (км = хвилини / 2).
    public static TravelMatrix Uniform(int size, double minutes)
    {
        var m = new double[size, size];
        for (var i = 0; i < size; i++)
        for (var j = 0; j < size; j++)
            m[i, j] = i == j ? 0 : minutes;
        return FromMinutes(m);
    }

    // Матриця із заданими хвилинами (км = хвилини / 2, тобто 30 км/год).
    public static TravelMatrix FromMinutes(double[,] minutes)
    {
        var n = minutes.GetLength(0);
        var km = new double[n, n];
        for (var i = 0; i < n; i++)
        for (var j = 0; j < n; j++)
            km[i, j] = minutes[i, j] / 2;
        return new TravelMatrix(km, (double[,])minutes.Clone(), isRoadData: true);
    }

    // Матриця по прямій для зупинок з координатами (0 — склад).
    public static TravelMatrix StraightLine(IEnumerable<PlanningStop> stops) =>
        StraightLineDistances.Build([Depot, .. stops.OrderBy(s => s.Index).Select(s => s.Location)]);

    public static PlanningInput Input(IReadOnlyList<PlanningStop> stops, params PlanningCourier[] couriers) =>
        new(Depot, couriers, stops, Settings);

    public static PlanningInput Input(PlanningSettings settings, IReadOnlyList<PlanningStop> stops, params PlanningCourier[] couriers) =>
        new(Depot, couriers, stops, settings);

    // Мости з довідника KeyLocations (schema.sql).
    public static List<BridgeStatus> Bridges(string? closed = null, string? slow = null) =>
    [
        Bridge("Північний міст", 50.4930, 30.5470, closed, slow),
        Bridge("Подільсько-Воскресенський міст", 50.4780, 30.5290, closed, slow),
        Bridge("міст Метро", 50.4440, 30.5700, closed, slow),
        Bridge("міст Патона", 50.4250, 30.5750, closed, slow),
        Bridge("Дарницький міст", 50.4120, 30.5890, closed, slow),
        Bridge("Південний міст", 50.3940, 30.6070, closed, slow),
    ];

    private static BridgeStatus Bridge(string name, double lat, double lon, string? closed, string? slow) =>
        new(name, new GeoPoint(lat, lon),
            name == closed ? "High" : name == slow ? "Medium" : null,
            name == closed ? "ДТП, джерело: введено вручну" : name == slow ? "затор, джерело: введено вручну" : null);
}
