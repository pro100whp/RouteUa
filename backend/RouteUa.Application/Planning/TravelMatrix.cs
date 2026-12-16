namespace RouteUa.Application.Planning;

public class TravelMatrix
{
    public TravelMatrix(double[,] km, double[,] minutes, bool isRoadData)
        : this(km, minutes, isRoadData, new string?[km.GetLength(0), km.GetLength(1)])
    {
    }

    private TravelMatrix(double[,] km, double[,] minutes, bool isRoadData, string?[,] notes)
    {
        Km = km;
        Minutes = minutes;
        IsRoadData = isRoadData;
        Notes = notes;
    }

    public double[,] Km { get; }
    public double[,] Minutes { get; }          // double.PositiveInfinity — проїзду немає
    public string?[,] Notes { get; }
    public bool IsRoadData { get; }
    public int Size => Km.GetLength(0);

    public bool IsReachable(int from, int to) => !double.IsPositiveInfinity(Minutes[from, to]);

    public int StartIndex { get; private init; }

    public TravelMatrix WithStart(int startIndex) => new(Km, Minutes, IsRoadData, Notes) { StartIndex = startIndex };
}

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

    // Формула гаверсинуса, км.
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
