namespace RouteUa.Application.Planning;

// Чому зупинку не вдалося розмістити — найімовірніша причина людською мовою.
public static class UnplacedReasons
{
    public static UnplacedStop Explain(PlanningStop stop, IReadOnlyList<CourierRoute> routes, TravelMatrix matrix)
    {
        if (routes.Count == 0)
            return new UnplacedStop(stop, "немає кур'єрів з транспортом", ExplanationKinds.Postponed);

        if (!routes.Any(r => r.CanCarry(stop)))
        {
            var freeKg = routes.Max(r => r.Courier.CapacityKg - r.LoadKg);
            var freeSeats = routes.Max(r => r.Courier.CapacitySeats - r.LoadSeats);
            return new UnplacedStop(stop,
                $"перевищено місткість усіх авто (потрібно {stop.WeightKg:0.#} кг / {stop.Seats} місць, вільно щонайбільше {freeKg:0.#} кг / {freeSeats} місць)",
                ExplanationKinds.Capacity);
        }

        if (!matrix.IsReachable(0, stop.Index))
            return new UnplacedStop(stop, "немає проїзду: усі мости через Дніпро закрито", ExplanationKinds.Postponed);

        var shift = ShiftsText(routes);
        if (stop.HasWindow)
            return new UnplacedStop(stop, $"вікно клієнта {FormatWindow(stop)} не вміщується в зміни кур'єрів ({shift})", ExplanationKinds.Postponed);

        return new UnplacedStop(stop, $"кур'єри не встигають у межах своїх змін ({shift})", ExplanationKinds.Postponed);
    }

    // «09:00–18:00» або, якщо зміни різні, «найраніше з 09:00, найпізніше до 18:00».
    private static string ShiftsText(IReadOnlyList<CourierRoute> routes)
    {
        var start = routes.Min(r => r.Courier.ShiftStart);
        var end = routes.Max(r => r.Courier.ShiftEnd);
        var allSame = routes.All(r => r.Courier.ShiftStart == start && r.Courier.ShiftEnd == end);
        return allSame ? $"{start:HH\\:mm}–{end:HH\\:mm}" : $"найраніше з {start:HH\\:mm}, найпізніше до {end:HH\\:mm}";
    }

    public static string FormatWindow(PlanningStop stop) =>
        $"{stop.WindowFrom?.ToString("HH:mm") ?? "…"}–{stop.WindowTo?.ToString("HH:mm") ?? "…"}";
}
