namespace RouteUa.Application.Planning;

// Матриця «звідки → куди»: кілометри й хвилини в дорозі між усіма точками плану
// (індекс 0 — склад, далі — зупинки). Notes — чому конкретний переїзд довший (міст закрито, затор).
public class TravelMatrix
{
    public TravelMatrix(double[,] km, double[,] minutes, bool isRoadData)
    {
        Km = km;
        Minutes = minutes;
        IsRoadData = isRoadData;
        Notes = new string?[km.GetLength(0), km.GetLength(1)];
    }

    public double[,] Km { get; }
    public double[,] Minutes { get; }          // double.PositiveInfinity — проїзду немає
    public string?[,] Notes { get; }
    public bool IsRoadData { get; }            // true — OSRM (дорогами), false — оцінка по прямій
    public int Size => Km.GetLength(0);

    public bool IsReachable(int from, int to) => !double.IsPositiveInfinity(Minutes[from, to]);

    // Для перепланування: кур'єр продовжує не зі складу, а з точки startIndex (де він зараз).
    // Копія матриці, у якій ВИЇЗД з точки 0 = виїзд зі startIndex, а повернення в точку 0 — як і раніше на склад.
    // Так увесь алгоритм (RouteTimeline, RouteOrdering) працює без змін.
    public TravelMatrix WithStart(int startIndex)
    {
        var copy = new TravelMatrix((double[,])Km.Clone(), (double[,])Minutes.Clone(), IsRoadData);
        for (var i = 0; i < Size; i++)
        for (var j = 0; j < Size; j++)
            copy.Notes[i, j] = Notes[i, j];
        for (var j = 1; j < Size; j++)
        {
            copy.Km[0, j] = Km[startIndex, j];
            copy.Minutes[0, j] = Minutes[startIndex, j];
            copy.Notes[0, j] = Notes[startIndex, j];
        }
        return copy;
    }
}

// Відстані «по прямій» — запасний варіант, коли OSRM недоступний.
public static class StraightLineDistances
{
    public const double RoadFactor = 1.3;          // дороги довші за пряму приблизно на 30 %
    public const double AverageSpeedKmh = 25;      // середня швидкість у місті з урахуванням світлофорів

    public static TravelMatrix Build(IReadOnlyList<GeoPoint> points)
    {
        var n = points.Count;
        var km = new double[n, n];
        var minutes = new double[n, n];
        for (var i = 0; i < n; i++)
        for (var j = 0; j < n; j++)
        {
            km[i, j] = HaversineKm(points[i], points[j]) * RoadFactor;
            minutes[i, j] = km[i, j] / AverageSpeedKmh * 60;
        }
        return new TravelMatrix(km, minutes, isRoadData: false);
    }

    // Відстань по поверхні Землі (формула гаверсинуса), км.
    public static double HaversineKm(GeoPoint a, GeoPoint b)
    {
        const double earthRadiusKm = 6371;
        var dLat = ToRadians(b.Latitude - a.Latitude);
        var dLon = ToRadians(b.Longitude - a.Longitude);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
                + Math.Cos(ToRadians(a.Latitude)) * Math.Cos(ToRadians(b.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * earthRadiusKm * Math.Asin(Math.Sqrt(h));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
