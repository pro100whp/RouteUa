using System.Text.RegularExpressions;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;

namespace RouteUa.Application.Reports;

// Розрахунки звітів (чисті функції — без БД, легко тестувати й пояснювати).
public static partial class ReportCalculator
{
    // Без вікна клієнта «із запізненням» — прибуття пізніше планового часу більше ніж на 30 хв.
    public const int LateToleranceMinutes = 30;

    // ---------- Доставки ----------

    public static DeliveriesReportDto BuildDeliveries(IReadOnlyList<DeliveryFact> facts)
    {
        var delivered = facts.Where(f => f.StatusCode == OrderStatusCodes.Delivered).ToList();
        var failed = facts.Where(f => f.StatusCode == OrderStatusCodes.Failed).ToList();
        var late = delivered.Count(f => IsLate(f) == true);
        var summary = new DeliverySummaryDto(facts.Count, delivered.Count, failed.Count,
            delivered.Count - late, late, facts.Count - delivered.Count - failed.Count);

        var reasons = failed.GroupBy(f => FailReasonOf(f.StatusReason))
            .Select(g => new FailReasonCountDto(g.Key, g.Count()))
            .OrderByDescending(r => r.Count).ThenBy(r => r.Reason).ToList();

        var days = facts.GroupBy(f => f.Date).OrderBy(g => g.Key)
            .Select(g => new DeliveryDayDto(g.Key,
                g.Count(f => f.StatusCode == OrderStatusCodes.Delivered && IsLate(f) != true),
                g.Count(f => f.StatusCode == OrderStatusCodes.Delivered && IsLate(f) == true),
                g.Count(f => f.StatusCode == OrderStatusCodes.Failed)))
            .ToList();

        var rows = facts.OrderBy(f => f.Date).ThenBy(f => f.CourierName).ThenBy(f => f.PlannedArrival).ThenBy(f => f.OrderId)
            .Select(f => new DeliveryRowDto(f.Date, f.OrderId, f.CustomerName, f.Address, f.CourierName, f.StatusCode, f.StatusName,
                f.StatusCode == OrderStatusCodes.Failed ? FailReasonOf(f.StatusReason) : null,
                f.WindowFrom, f.WindowTo, f.PlannedArrival, f.ActualArrival, IsLate(f)))
            .ToList();
        return new DeliveriesReportDto(summary, reasons, days, rows);
    }

    // Вчасно чи із запізненням (лише для доставлених з відомим часом прибуття; інакше null).
    // Є вікно клієнта — запізнення, якщо приїхали після його кінця; немає — якщо пізніше плану більше ніж на 30 хв.
    public static bool? IsLate(DeliveryFact fact)
    {
        if (fact.StatusCode != OrderStatusCodes.Delivered || fact.ActualArrival is not { } arrival) return null;
        if (fact.WindowTo is { } windowTo) return TimeOnly.FromDateTime(arrival) > windowTo;
        if (fact.PlannedArrival is { } planned) return arrival > planned.AddMinutes(LateToleranceMinutes);
        return false;
    }

    // «Не вдалося: немає вдома — не відповідає» → «немає вдома». Текст причини пише CourierStopService.
    public static string FailReasonOf(string? reason)
    {
        const string prefix = "Не вдалося: ";
        if (string.IsNullOrWhiteSpace(reason) || !reason.StartsWith(prefix)) return "без причини";
        var text = reason[prefix.Length..];
        var dash = text.IndexOf(" — ", StringComparison.Ordinal);
        return (dash >= 0 ? text[..dash] : text).Trim();
    }

    // ---------- Кур'єри ----------

    // Км, години, доставки й виплата — лише за завершеними маршрутами (за ними нараховано виплату).
    public static CouriersReportDto BuildCouriers(IReadOnlyList<CourierRouteFact> facts)
    {
        var rows = facts.GroupBy(f => (f.CourierId, f.CourierName))
            .Select(g => CourierRow(g.Key.CourierId, g.Key.CourierName, g.ToList()))
            .OrderBy(r => r.CourierName).ToList();
        return new CouriersReportDto(rows, CourierRow(null, "Разом", facts));
    }

    private static CourierReportRowDto CourierRow(int? courierId, string name, IReadOnlyCollection<CourierRouteFact> facts)
    {
        var done = facts.Where(f => f.IsCompleted).ToList();
        var hours = done.Sum(f => f.Hours);
        var shiftHours = done.Sum(f => f.ShiftHours);
        return new CourierReportRowDto(courierId, name, done.Count, done.Sum(f => f.Km), hours,
            done.Sum(f => f.Deliveries), done.Sum(f => f.Failed), done.Sum(f => f.Payout), Percent(hours, shiftHours));
    }

    // ---------- Економія ----------

    public static SavingsReportDto BuildSavings(IReadOnlyList<PlanSavingFact> facts, decimal fuelPricePerLiter)
    {
        var rows = facts.OrderBy(f => f.Date).Select(f => SavingsRow(f.Date, [f], fuelPricePerLiter)).ToList();
        return new SavingsReportDto(rows, SavingsRow(null, facts, fuelPricePerLiter), fuelPricePerLiter);
    }

    // Зекономлене пальне = зекономлені км × витрата на 100 км / 100; у гривнях — × ціна літра.
    private static SavingsRowDto SavingsRow(DateOnly? date, IReadOnlyCollection<PlanSavingFact> facts, decimal fuelPrice)
    {
        var naiveKm = facts.Sum(f => f.NaiveKm);
        var optimizedKm = facts.Sum(f => f.OptimizedKm);
        var naiveHours = Hours(facts.Sum(f => f.NaiveMinutes));
        var optimizedHours = Hours(facts.Sum(f => f.OptimizedMinutes));
        var liters = Round(facts.Sum(f => (f.NaiveKm - f.OptimizedKm) * f.FuelPer100Km / 100));
        decimal? percent = naiveKm > 0 ? Math.Round((naiveKm - optimizedKm) / naiveKm * 100, 1, MidpointRounding.AwayFromZero) : null;
        return new SavingsRowDto(date, naiveKm, optimizedKm, naiveKm - optimizedKm, percent,
            naiveHours, optimizedHours, naiveHours - optimizedHours, liters, Round(liters * fuelPrice));
    }

    // ---------- Вплив світла і доріг ----------

    public static ImpactReportDto BuildImpact(IReadOnlyList<ExplanationFact> facts)
    {
        var rows = facts.GroupBy(f => f.Date).OrderBy(g => g.Key).Select(g => ImpactRow(g.Key, g.ToList())).ToList();
        return new ImpactReportDto(rows, new ImpactRowDto(null,
            rows.Sum(r => r.MovedByOutage), rows.Sum(r => r.NotPlacedByOutage), rows.Sum(r => r.RoutesChangedByEvents), rows.Sum(r => r.RoadEvents)));
    }

    // Рахуємо з пояснень алгоритму (PlanExplainer):
    // - світло, пояснення до зупинки з «поставлено на» — замовлення перенесено на час зі світлом;
    // - світло, пояснення без зупинки — замовлення не розміщено (запропоновано інший день);
    // - дорожня подія до зупинки — маршрут цієї зупинки змінено (об'їзд); без зупинки — подія на мосту, врахована в плані.
    private static ImpactRowDto ImpactRow(DateOnly date, IReadOnlyCollection<ExplanationFact> facts)
    {
        var outage = facts.Where(f => f.Kind == ExplanationKinds.Outage).ToList();
        var moved = outage.Where(f => f.RouteStopId != null && f.Text.Contains("поставлено на")).SelectMany(f => OrderNumbers(f.Text)).Distinct().Count();
        var notPlaced = outage.Where(f => f.RouteStopId == null).SelectMany(f => OrderNumbers(f.Text)).Distinct().Count();
        var events = facts.Where(f => f.Kind == ExplanationKinds.RoadEvent).ToList();
        var routes = events.Where(f => f.RouteId != null).Select(f => f.RouteId).Distinct().Count();
        return new ImpactRowDto(date, moved, notPlaced, routes, events.Count(f => f.RouteStopId == null));
    }

    // Номери замовлень у тексті пояснення: «№12, №13 (…) поставлено на …» → 12, 13.
    public static IEnumerable<int> OrderNumbers(string text) =>
        OrderNumberRegex().Matches(text).Select(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"№(\d+)")]
    private static partial Regex OrderNumberRegex();

    // ---------- Виплати ----------

    public static PayoutsReportDto BuildPayouts(IReadOnlyList<PayoutRowDto> rows)
    {
        var totals = rows.GroupBy(r => (r.CourierId, r.CourierName))
            .Select(g => new PayoutCourierTotalDto(g.Key.CourierId, g.Key.CourierName, g.Count(), g.Sum(r => r.Amount),
                g.Where(r => r.IsPaid).Sum(r => r.Amount), g.Where(r => !r.IsPaid).Sum(r => r.Amount)))
            .OrderBy(t => t.CourierName).ToList();
        return new PayoutsReportDto(rows.OrderBy(r => r.Date).ThenBy(r => r.CourierName).ToList(), totals,
            rows.Sum(r => r.Amount), rows.Where(r => !r.IsPaid).Sum(r => r.Amount));
    }

    // ---------- Допоміжне ----------

    private static decimal Hours(int minutes) => Round(minutes / 60m);

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static int Percent(decimal part, decimal whole) => whole > 0 ? (int)Math.Round(part / whole * 100, MidpointRounding.AwayFromZero) : 0;
}
