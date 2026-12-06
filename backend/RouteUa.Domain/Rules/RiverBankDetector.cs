namespace RouteUa.Domain.Rules;

// Визначає берег Дніпра (правий/лівий) за координатами точки в Києві.
// Русло наближено ламаною лінією через мости (координати — як у довіднику KeyLocations, schema.sql):
// для широти точки шукаємо довготу річки (лінійна інтерполяція між сусідніми мостами);
// точка східніше річки — лівий берег, західніше — правий.
// Це наближення (острови й затоки не враховуються), але для розподілу замовлень його достатньо.
public static class RiverBankDetector
{
    public const string Left = "Left";
    public const string Right = "Right";

    // Точки русла з півночі на південь: (широта, довгота).
    private static readonly (double Latitude, double Longitude)[] RiverLine =
    [
        (50.4930, 30.5470), // Північний міст
        (50.4780, 30.5290), // Подільсько-Воскресенський міст
        (50.4440, 30.5700), // міст Метро
        (50.4250, 30.5750), // міст Патона
        (50.4120, 30.5890), // Дарницький міст
        (50.3940, 30.6070), // Південний міст
    ];

    public static string Detect(double latitude, double longitude)
    {
        return longitude > RiverLongitudeAt(latitude) ? Left : Right;
    }

    // Довгота русла на заданій широті. Північніше/південніше крайніх мостів — довгота крайнього моста.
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
        return RiverLine[^1].Longitude; // сюди не дійдемо: усі випадки перевірені вище
    }
}
