namespace RouteUa.Application.Couriers;

public record PayoutRates(decimal PerKm, decimal PerDelivery, decimal PerHour, decimal PerFloorOnFoot = 0);

public record PayoutResult(decimal Km, int Deliveries, decimal Hours, int FloorsOnFoot, decimal Amount);

// сума = км × ставка + доставлені × ставка + години × ставка + поверхи пішки через відключення × надбавка.
public static class PayoutCalculator
{
    public static PayoutResult Calculate(PayoutRates rates, decimal km, int deliveries, DateTime start, DateTime end, int floorsOnFoot = 0)
    {
        var hours = end > start ? Round((decimal)(end - start).TotalHours) : 0;
        km = Round(Math.Max(km, 0));
        var amount = km * rates.PerKm + deliveries * rates.PerDelivery + hours * rates.PerHour + floorsOnFoot * rates.PerFloorOnFoot;
        return new PayoutResult(km, deliveries, hours, floorsOnFoot, Round(amount));
    }

    // Половинку завжди вгору: Math.Round за замовчуванням округлює 42,345 до 42,34.
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
