namespace RouteUa.Application.Planning;

// Правила «потрібен ліфт» і час обслуговування зупинки (розділ 5.4 і 7 специфікації).
public static class ServiceTimeRules
{
    public const double BaseServiceMinutes = 5;      // передати замовлення, отримати оплату
    public const double ExtraOrderMinutes = 2;       // кожне наступне замовлення в тому ж будинку
    public const double MinutesPerFloorOnFoot = 1;   // підйом пішки (без ліфта або коли немає світла)

    // Потрібен ліфт: поверх ≥ порогу І вага ≥ порогу І ліфт у будинку є (пороги — налаштування бізнесу).
    // Якщо ліфта в будинку немає взагалі, правило не діє: несуть пішки за будь-яких умов.
    public static bool NeedsLift(PlanningOrder order, PlanningSettings settings) =>
        order.HasLift && order.Floor >= settings.LiftFloorThreshold && order.WeightKg >= settings.LiftWeightThresholdKg;

    public static bool NeedsLift(PlanningStop stop, PlanningSettings settings) =>
        stop.Orders.Any(o => NeedsLift(o, settings));

    // Чи немає світла в будинку протягом [from; to) хвилин доби.
    public static bool HasOutage(PlanningStop stop, double fromMinute, double toMinute) =>
        stop.Outages.Any(o => o.Overlaps(fromMinute, toMinute));

    // Час обслуговування зупинки. continuesPrevious — попередня зупинка була в тому ж будинку (ручне розділення),
    // тоді базові 5 хв уже враховані і рахуємо лише додаткові.
    public static double ServiceMinutes(PlanningStop stop, bool liftWorks, bool continuesPrevious = false) =>
        OrderServiceMinutes(stop, liftWorks, continuesPrevious).Sum();

    // Час кожного замовлення зупинки окремо (так зберігаємо в RouteStops: один рядок — одне замовлення).
    public static List<double> OrderServiceMinutes(PlanningStop stop, bool liftWorks, bool continuesPrevious = false) =>
        stop.Orders.Select((order, i) =>
        {
            var isFirstInVisit = i == 0 && !continuesPrevious;
            var walks = !order.HasLift || !liftWorks;
            return (isFirstInVisit ? BaseServiceMinutes : ExtraOrderMinutes) + (walks ? WalkingMinutes(order) : 0);
        }).ToList();

    // Підйом пішки: перший поверх — без сходів.
    public static double WalkingMinutes(PlanningOrder order) => Math.Max(0, order.Floor - 1) * MinutesPerFloorOnFoot;
}
