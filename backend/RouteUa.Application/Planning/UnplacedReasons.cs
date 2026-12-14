namespace RouteUa.Application.Planning;

// Чому зупинку не вдалося розмістити — найімовірніша причина людською мовою.
public static class UnplacedReasons
{
    public static UnplacedStop Explain(PlanningStop stop, IReadOnlyList<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings)
    {
        if (routes.Count == 0)
            return new UnplacedStop(stop, "немає кур'єрів з транспортом", ExplanationKinds.Postponed);

        var unplaced = MainReason(stop, routes, matrix, settings);
        return unplaced with { Checks = routes.Select(r => $"{r.Courier.CourierName}: {CourierCheck(r, stop, matrix, settings)}").ToList() };
    }

    // Яку саме умову не вдалося виконати в цього кур'єра (коротко).
    public static string CourierCheck(CourierRoute route, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        var courier = route.Courier;
        if (stop.ForcedCourierId is { } forced && forced != courier.CourierId) return "замовлення закріплено за іншим кур'єром";
        if (stop.WeightKg > courier.CapacityKg || stop.Seats > courier.CapacitySeats)
            return $"не вміститься в «{courier.VehicleName}» — {stop.WeightKg:0.#} кг / {stop.Seats} місць при місткості {courier.CapacityKg:0.#} кг / {courier.CapacitySeats} місць";
        if (!matrix.IsReachable(0, stop.Index)) return "немає проїзду — мости закрито";
        if (stop.WindowFrom >= courier.ShiftEnd || stop.WindowTo <= courier.ShiftStart)
            return $"працює {courier.ShiftStart:HH\\:mm}–{courier.ShiftEnd:HH\\:mm}, а вікно клієнта {FormatWindow(stop)}";

        // Чи встиг би він, якби віз лише це замовлення?
        var alone = RouteTimeline.Calculate(courier, [stop], matrix, settings);
        if (alone.Violations == 0)
            return $"встиг би лише без інших зупинок — вони порушили б свої вікна або зміну (у маршруті вже {route.Stops.Count} зуп.)";
        if (alone.Stops[0].LiftWithoutPower) return "у його зміну й вікно клієнта немає світла для ліфта";
        if (alone.Stops[0].WindowViolated) return $"доїде не раніше {RouteTimeline.FormatMinute(alone.Stops[0].ArrivalMinute)}, а вікно клієнта — до {stop.WindowTo:HH\\:mm}";
        return $"повернувся б о {RouteTimeline.FormatMinute(alone.EndMinute)} — після кінця зміни ({courier.ShiftEnd:HH\\:mm})";
    }

    private static UnplacedStop MainReason(PlanningStop stop, IReadOnlyList<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings)
    {
        if (!routes.Any(r => r.CanCarry(stop)))
            return new UnplacedStop(stop,
                $"не вміщується в жоден транспорт — місткість замала (потрібно {stop.WeightKg:0.#} кг / {stop.Seats} місць, " +
                $"найбільший — {routes.Max(r => r.Courier.CapacityKg):0.#} кг / {routes.Max(r => r.Courier.CapacitySeats)} місць)",
                ExplanationKinds.Capacity);

        if (!matrix.IsReachable(0, stop.Index))
            return new UnplacedStop(stop, "немає проїзду: усі мости через Дніпро закрито", ExplanationKinds.Postponed);

        // Вікно клієнта зовсім поза змінами — головна причина, навіть якщо ще й немає світла.
        var shift = ShiftsText(routes);
        var (workFrom, workTo) = WorkDay(routes);
        if (stop.WindowFrom >= workTo || stop.WindowTo <= workFrom)
            return new UnplacedStop(stop, $"вікно клієнта {FormatWindow(stop)} не вміщується в зміни кур'єрів ({shift})", ExplanationKinds.Postponed);

        if (ServiceTimeRules.NeedsLift(stop, settings) && stop.Outages.Count > 0)
            return NoLightWindow(stop, routes);

        if (stop.HasWindow)
            return new UnplacedStop(stop, $"вікно клієнта {FormatWindow(stop)} не вміщується в зміни кур'єрів ({shift})", ExplanationKinds.Postponed);

        return new UnplacedStop(stop, $"кур'єри не встигають у межах своїх змін ({shift})", ExplanationKinds.Postponed);
    }

    // «Потрібен ліфт», а поставити у час зі світлом (з запасом 15 хв) не вдалося — пропонуємо вікно на завтра.
    public static UnplacedStop NoLightWindow(PlanningStop stop, IReadOnlyList<CourierRoute> routes)
    {
        var (workFrom, workTo) = WorkDay(routes);
        var heavy = stop.Orders.OrderByDescending(o => o.Floor).First();
        var today = OutageRules.LightWindows(stop.Outages,
            stop.WindowFrom is { } wf && wf > workFrom ? wf : workFrom,
            stop.WindowTo is { } wt && wt < workTo ? wt : workTo);
        var why = today.Count == 0
            ? "вікна зі світлом немає"
            : $"світло з запасом {OutageRules.PowerMarginMinutes:0} хв є лише {string.Join(", ", today)}, але кур'єри в цей час не встигають";

        var tomorrow = OutageRules.SuggestTomorrow(stop, workFrom, workTo) switch
        {
            null => "графік відключень на завтра ще невідомий",
            "" => "завтра вікна зі світлом теж немає",
            var window => $"пропонуємо на завтра у {window}",
        };
        return new UnplacedStop(stop,
            $"потрібен ліфт ({heavy.Floor} поверх, {stop.WeightKg:0.#} кг), відключення {string.Join(", ", stop.Outages)} — {why}; {tomorrow}",
            ExplanationKinds.Outage);
    }

    // Робочий день кур'єрів: найраніший початок і найпізніший кінець змін (без кур'єрів — типові 09:00–18:00).
    private static (TimeOnly From, TimeOnly To) WorkDay(IReadOnlyList<CourierRoute> routes) => routes.Count == 0
        ? (PlanningSettings.DefaultShiftStart, PlanningSettings.DefaultShiftEnd)
        : (routes.Min(r => r.Courier.ShiftStart), routes.Max(r => r.Courier.ShiftEnd));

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
