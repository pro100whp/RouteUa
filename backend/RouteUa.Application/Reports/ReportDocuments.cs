using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Services;

namespace RouteUa.Application.Reports;

// Звіти (DTO) → документи для експорту: які колонки, як підписати значення.
public static class ReportDocuments
{
    public static List<ReportSection> Deliveries(DeliveriesReportDto report)
    {
        var s = report.Summary;
        var summary = new ReportSection("Підсумок", ["Показник", "Кількість"],
        [
            ["Усього замовлень", s.Total], ["Доставлено", s.Delivered], ["  з них вчасно", s.OnTime], ["  із запізненням", s.Late],
            ["Не вдалося", s.Failed], ["Інші статуси (нові, заплановані, скасовані)", s.Other],
        ], Notes: [$"Запізнення: після кінця вікна клієнта, а без вікна — пізніше плану більше ніж на {ReportCalculator.LateToleranceMinutes} хв."]);
        var reasons = new ReportSection("Причини «Не вдалося»", ["Причина", "Кількість"],
            report.FailReasons.Select(r => new object?[] { r.Reason, r.Count }).ToList());
        var rows = new ReportSection("Замовлення",
            ["Дата", "№", "Клієнт", "Адреса", "Кур'єр", "Статус", "Причина", "Вікно", "План", "Факт", "Вчасно"],
            report.Rows.Select(r => new object?[]
            {
                Date(r.Date), r.OrderId, r.CustomerName, r.Address, r.CourierName ?? "—", r.StatusName, r.FailReason ?? "",
                Window(r.WindowFrom, r.WindowTo), Clock(r.PlannedArrival), Clock(r.ActualArrival),
                r.IsLate switch { true => "запізнення", false => "так", null => "" },
            }).ToList());
        return [summary, reasons, rows];
    }

    public static List<ReportSection> Couriers(CouriersReportDto report)
    {
        static object?[] Row(CourierReportRowDto r) =>
            [r.CourierName, r.Routes, r.Km, r.Hours, r.Deliveries, r.Failed, r.Payout, r.ShiftUsagePercent];
        return [new ReportSection(null,
            ["Кур'єр", "Маршрутів", "Км", "Години", "Доставлено", "Не вдалося", "Виплата, ₴", "Використання зміни, %"],
            report.Rows.Select(Row).ToList(), Row(report.Total),
            ["Лише завершені маршрути. Використання зміни — фактичні години маршрутів від годин змін."])];
    }

    public static List<ReportSection> Savings(SavingsReportDto report)
    {
        static object?[] Row(SavingsRowDto r) =>
        [
            r.Date is { } d ? Date(d) : "Разом", r.NaiveKm, r.OptimizedKm, r.SavedKm, r.SavedPercent,
            r.NaiveHours, r.OptimizedHours, r.SavedHours, r.SavedFuelLiters, r.SavedFuelUah,
        ];
        return [new ReportSection(null,
            ["Дата", "Км без оптимізації", "Км за планом", "Економія, км", "Економія, %", "Год без оптимізації", "Год за планом", "Економія, год", "Пальне, л", "Пальне, ₴"],
            report.Rows.Select(Row).ToList(), Row(report.Total),
            [$"Без оптимізації — замовлення за порядком надходження, порівну між кур'єрами. Ціна пального: {report.FuelPricePerLiter:0.00} ₴/л, " +
             "витрата — середня для машин плану. Від'ємна економія — режим «Рівномірно» свідомо додав км, щоб вирівняти зміни."])];
    }

    public static List<ReportSection> Impact(ImpactReportDto report)
    {
        static object?[] Row(ImpactRowDto r) =>
            [r.Date is { } d ? Date(d) : "Разом", r.MovedByOutage, r.NotPlacedByOutage, r.RoutesChangedByEvents, r.RoadEvents];
        return [new ReportSection(null,
            ["Дата", "Перенесено через світло", "Не розміщено через світло", "Маршрутів змінено через події", "Подій на мостах"],
            report.Rows.Select(Row).ToList(), Row(report.Total),
            ["Перенесено — «потрібен ліфт» поставлено на час, коли є світло. Не розміщено — світла немає на весь час змін (запропоновано інший день)."])];
    }

    public static List<ReportSection> Payouts(PayoutsReportDto report)
    {
        var rows = new ReportSection("Нарахування",
            ["Дата", "Кур'єр", "Км", "Доставки", "Години", "Поверхів пішки", "Сума, ₴", "Виплачено"],
            report.Rows.Select(r => new object?[]
            {
                Date(r.Date), r.CourierName, r.Km, r.Deliveries, r.Hours, r.FloorsOnFoot, r.Amount,
                r.IsPaid ? $"так{(r.PaidAt is { } at ? $", {KyivClock.FromUtc(at):dd.MM.yyyy}" : "")}" : "ні",
            }).ToList(),
            ["Разом", "", report.Rows.Sum(r => r.Km), report.Rows.Sum(r => r.Deliveries), report.Rows.Sum(r => r.Hours), report.Rows.Sum(r => r.FloorsOnFoot), report.TotalAmount, ""]);
        var totals = new ReportSection("Разом по кур'єрах",
            ["Кур'єр", "Маршрутів", "Нараховано, ₴", "Виплачено, ₴", "До виплати, ₴"],
            report.Totals.Select(t => new object?[] { t.CourierName, t.Routes, t.Amount, t.Paid, t.Unpaid }).ToList(),
            ["Разом", report.Totals.Sum(t => t.Routes), report.TotalAmount, report.TotalAmount - report.UnpaidAmount, report.UnpaidAmount]);
        return [totals, rows];
    }

    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy");

    private static string Clock(DateTime? value) => value?.ToString("HH:mm") ?? "";

    private static string Window(TimeOnly? from, TimeOnly? to) =>
        from == null && to == null ? "" : $"{from?.ToString("HH:mm") ?? "…"}–{to?.ToString("HH:mm") ?? "…"}";
}
