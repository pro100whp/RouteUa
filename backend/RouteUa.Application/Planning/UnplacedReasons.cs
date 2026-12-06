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

        var shift = $"{routes[0].Courier.ShiftStart:HH\\:mm}–{routes[0].Courier.ShiftEnd:HH\\:mm}";
        if (stop.HasWindow)
            return new UnplacedStop(stop, $"вікно клієнта {FormatWindow(stop)} не вміщується в зміну кур'єрів ({shift})", ExplanationKinds.Postponed);

        return new UnplacedStop(stop, $"кур'єри не встигають у межах зміни ({shift})", ExplanationKinds.Postponed);
    }

    public static string FormatWindow(PlanningStop stop) =>
        $"{stop.WindowFrom?.ToString("HH:mm") ?? "…"}–{stop.WindowTo?.ToString("HH:mm") ?? "…"}";
}
