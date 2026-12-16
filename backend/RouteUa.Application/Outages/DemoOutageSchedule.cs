using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;

namespace RouteUa.Application.Outages;

// Детерміновані: той самий будинок і дата завжди дають той самий графік.
public static class DemoOutageSchedule
{
    public static List<TimeRange> For(int addressId, DateOnly date)
    {
        var random = new Random(addressId * 7919 + date.DayNumber * 104_729);
        var count = random.Next(3);
        var result = new List<TimeRange>();
        var hour = 6 + random.Next(4);
        for (var i = 0; i < count && hour < 20; i++)
        {
            var length = 2 + random.Next(3);
            var end = Math.Min(hour + length, 22);
            result.Add(new TimeRange(new TimeOnly(hour, 0), new TimeOnly(end, 0)));
            hour = end + 3 + random.Next(4);
        }
        return result;
    }
}

public class DemoOutageProvider : IOutageProvider
{
    public string Source => "Demo";

    public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
        Task.FromResult<List<TimeRange>?>(DemoOutageSchedule.For(address.AddressId, date));
}

public class ManualOutageProvider : IOutageProvider
{
    public string Source => "Manual";

    public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
        Task.FromResult<List<TimeRange>?>(null);
}
