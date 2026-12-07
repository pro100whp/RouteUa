using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;

namespace RouteUa.Application.Outages;

// Демо-графіки відключень: для показу системи без доступу до ДТЕК.
// Детерміновані — той самий будинок і дата завжди дають той самий графік (повторне «оновлення» нічого не змінює).
// Приблизно в третини будинків відключень немає, в інших — 1–2 вимкнення по 2–4 год між 06:00 і 22:00.
public static class DemoOutageSchedule
{
    public static List<TimeRange> For(int addressId, DateOnly date)
    {
        var random = new Random(addressId * 7919 + date.DayNumber * 104_729);   // з seed Random дає однакову послідовність
        var count = random.Next(3);                                            // 0, 1 або 2 вимкнення
        var result = new List<TimeRange>();
        var hour = 6 + random.Next(4);                                         // перше — не раніше 06:00
        for (var i = 0; i < count && hour < 20; i++)
        {
            var length = 2 + random.Next(3);                                   // 2–4 год
            var end = Math.Min(hour + length, 22);
            result.Add(new TimeRange(new TimeOnly(hour, 0), new TimeOnly(end, 0)));
            hour = end + 3 + random.Next(4);                                    // світло щонайменше 3 год між вимкненнями
        }
        return result;
    }
}

// OUTAGE_PROVIDER=Demo
public class DemoOutageProvider : IOutageProvider
{
    public string Source => "Demo";

    public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
        Task.FromResult<List<TimeRange>?>(DemoOutageSchedule.For(address.AddressId, date));
}

// OUTAGE_PROVIDER=Manual — автоматичного джерела немає, графіки вводить диспетчер.
public class ManualOutageProvider : IOutageProvider
{
    public string Source => "Manual";

    public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
        Task.FromResult<List<TimeRange>?>(null);
}
