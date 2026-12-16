namespace RouteUa.Domain.Rules;

// Русло наближено ламаною через мости: східніше — лівий берег; острови й затоки не враховуються, для розподілу замовлень досить.
public static class RiverBankDetector
{
    public const string Left = "Left";
    public const string Right = "Right";

    private static readonly (double Latitude, double Longitude)[] RiverLine =
    [
        (50.4930, 30.5470),
        (50.4780, 30.5290),
        (50.4440, 30.5700),
        (50.4250, 30.5750),
        (50.4120, 30.5890),
        (50.3940, 30.6070),
    ];

    public static string Detect(double latitude, double longitude)
    {
        return longitude > RiverLongitudeAt(latitude) ? Left : Right;
    }

    public static double RiverLongitudeAt(double latitude)
    {
        if (latitude >= RiverLine[0].Latitude) return RiverLine[0].Longitude;
        if (latitude <= RiverLine[^1].Latitude) return RiverLine[^1].Longitude;

        for (var i = 0; i < RiverLine.Length - 1; i++)
        {
            var north = RiverLine[i];
            var south = RiverLine[i + 1];
            if (latitude <= north.Latitude && latitude >= south.Latitude)
            {
                var share = (north.Latitude - latitude) / (north.Latitude - south.Latitude);
                return north.Longitude + share * (south.Longitude - north.Longitude);
            }
        }
        return RiverLine[^1].Longitude;
    }
}
