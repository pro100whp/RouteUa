using ClosedXML.Excel;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Planning;
using RouteUa.Application.Reports;
using RouteUa.Infrastructure.Reports;

namespace RouteUa.Tests.Reports;

// Розрахунки звітів: доставки (вчасно / запізнення / причини), кур'єри, економія з пальним, вплив світла і доріг,
// виплати, посилання Google Maps і експорт у файли.
public class ReportCalculatorTests
{
    private static readonly DateOnly Day1 = new(2026, 12, 1);
    private static readonly DateOnly Day2 = new(2026, 12, 2);

    private static DateTime At(DateOnly date, int hour, int minute) => date.ToDateTime(new TimeOnly(hour, minute));

    private static DeliveryFact Delivery(int id, string status, DateTime? planned = null, DateTime? actual = null,
        TimeOnly? windowTo = null, string? reason = null, DateOnly? date = null) =>
        new(date ?? Day1, id, "Клієнт", "вулиця Хрещатик, 1", "Олег", status, status, reason, null, windowTo, planned, actual);

    // ---------- Доставки ----------

    [Fact]
    public void Lateness_UsesWindowEnd_OrPlannedTimePlusTolerance()
    {
        Assert.False(ReportCalculator.IsLate(Delivery(1, "Delivered", actual: At(Day1, 11, 59), windowTo: new TimeOnly(12, 0))));
        Assert.True(ReportCalculator.IsLate(Delivery(2, "Delivered", actual: At(Day1, 12, 1), windowTo: new TimeOnly(12, 0))));
        // Без вікна: 30 хв запасу від планового часу.
        Assert.False(ReportCalculator.IsLate(Delivery(3, "Delivered", At(Day1, 10, 0), At(Day1, 10, 30))));
        Assert.True(ReportCalculator.IsLate(Delivery(4, "Delivered", At(Day1, 10, 0), At(Day1, 10, 31))));
        // Не доставлено або немає факту — не оцінюємо.
        Assert.Null(ReportCalculator.IsLate(Delivery(5, "Failed", At(Day1, 10, 0), At(Day1, 12, 0))));
        Assert.Null(ReportCalculator.IsLate(Delivery(6, "Delivered", At(Day1, 10, 0))));
    }

    [Theory]
    [InlineData("Не вдалося: немає вдома — телефон вимкнено", "немає вдома")]
    [InlineData("Не вдалося: відмова", "відмова")]
    [InlineData("Не вдалося: немає доступу · повторна спроба 1 — 15.12", "немає доступу")]
    [InlineData(null, "без причини")]
    [InlineData("скасовано диспетчером", "без причини")]
    public void FailReason_IsTakenFromHistoryText(string? reason, string expected) =>
        Assert.Equal(expected, ReportCalculator.FailReasonOf(reason));

    [Fact]
    public void Deliveries_CountsSummaryReasonsAndDays()
    {
        var facts = new List<DeliveryFact>
        {
            Delivery(1, "Delivered", At(Day1, 10, 0), At(Day1, 10, 10)),                              // вчасно
            Delivery(2, "Delivered", At(Day1, 11, 0), At(Day1, 12, 0)),                               // запізнення
            Delivery(3, "Failed", reason: "Не вдалося: немає вдома"),
            Delivery(4, "Failed", reason: "Не вдалося: немає вдома — не відповідає", date: Day2),
            Delivery(5, "Failed", reason: "Не вдалося: відмова", date: Day2),
            Delivery(6, "Planned", date: Day2),
        };

        var report = ReportCalculator.BuildDeliveries(facts);

        Assert.Equal(new DeliverySummaryDto(Total: 6, Delivered: 2, Failed: 3, OnTime: 1, Late: 1, Other: 1), report.Summary);
        Assert.Equal([new FailReasonCountDto("немає вдома", 2), new FailReasonCountDto("відмова", 1)], report.FailReasons);
        Assert.Equal([new DeliveryDayDto(Day1, 1, 1, 1), new DeliveryDayDto(Day2, 0, 0, 2)], report.Days);
        Assert.Equal("немає вдома", report.Rows.Single(r => r.OrderId == 4).FailReason);
    }

    // ---------- Кур'єри ----------

    [Fact]
    public void Couriers_SumOnlyCompletedRoutes_AndShiftUsage()
    {
        var facts = new List<CourierRouteFact>
        {
            new(1, "Олег", Day1, true, 40.5m, 6m, 10, 1, 649m, 9m),
            new(1, "Олег", Day2, true, 30m, 3m, 8, 0, 440m, 9m),
            new(1, "Олег", Day2.AddDays(1), false, 0, 0, 0, 0, 0, 9m),     // ще в дорозі — не рахуємо
            new(2, "Тарас", Day1, true, 20m, 4.5m, 6, 2, 310m, 6m),
        };

        var report = ReportCalculator.BuildCouriers(facts);

        var oleh = report.Rows.Single(r => r.CourierId == 1);
        Assert.Equal((2, 70.5m, 9m, 18, 1, 1089m), (oleh.Routes, oleh.Km, oleh.Hours, oleh.Deliveries, oleh.Failed, oleh.Payout));
        Assert.Equal(50, oleh.ShiftUsagePercent);              // 9 год маршрутів із 18 год змін
        Assert.Equal(75, report.Rows.Single(r => r.CourierId == 2).ShiftUsagePercent);
        Assert.Equal((3, 90.5m, 1399m), (report.Total.Routes, report.Total.Km, report.Total.Payout));
        Assert.Equal(56, report.Total.ShiftUsagePercent);      // 13,5 з 24
    }

    // ---------- Економія ----------

    [Fact]
    public void Savings_CountsKmHoursAndFuelMoney()
    {
        var facts = new List<PlanSavingFact>
        {
            new(Day1, NaiveKm: 100m, OptimizedKm: 80m, NaiveMinutes: 600, OptimizedMinutes: 480, FuelPer100Km: 10m),
            new(Day2, NaiveKm: 50m, OptimizedKm: 55m, NaiveMinutes: 300, OptimizedMinutes: 330, FuelPer100Km: 8m),  // «Рівномірно» додав км
        };

        var report = ReportCalculator.BuildSavings(facts, fuelPricePerLiter: 60m);

        var first = report.Rows[0];
        Assert.Equal((20m, 20.0m, 2m, 2m, 120m), (first.SavedKm, first.SavedPercent, first.SavedHours, first.SavedFuelLiters, first.SavedFuelUah));
        var second = report.Rows[1];
        Assert.Equal((-5m, -0.4m, -24m), (second.SavedKm, second.SavedFuelLiters, second.SavedFuelUah));
        Assert.Equal((150m, 135m, 15m, 10.0m), (report.Total.NaiveKm, report.Total.OptimizedKm, report.Total.SavedKm, report.Total.SavedPercent));
        Assert.Equal((1.6m, 96m, 1.5m), (report.Total.SavedFuelLiters, report.Total.SavedFuelUah, report.Total.SavedHours));
    }

    [Fact]
    public void Savings_WithoutPlans_HasNoPercent()
    {
        var report = ReportCalculator.BuildSavings([], 60m);

        Assert.Empty(report.Rows);
        Assert.Null(report.Total.SavedPercent);
        Assert.Equal(0m, report.Total.SavedFuelUah);
    }

    // ---------- Вплив світла і доріг ----------

    [Fact]
    public void Impact_CountsOrdersAndRoutesFromExplanations()
    {
        var facts = new List<ExplanationFact>
        {
            new(Day1, ExplanationKinds.Outage, 11, 1, "№5 (16 поверх, 60 кг) поставлено на 14:20: 11:00–14:00 за адресою немає світла, потрібен ліфт."),
            new(Day1, ExplanationKinds.Outage, 12, 1, "№6: прибуття о 10:00, світло вимикають 16:00–20:00 — ліфт працюватиме."),   // не перенесено
            new(Day1, ExplanationKinds.Outage, 13, 2, "ℹ️ №7: о 12:00 світла немає, але ліфт не потрібен."),
            new(Day1, ExplanationKinds.Outage, null, null, "№8, №9 (проспект Голосіївський, 76) не розміщено: світла немає."),
            new(Day1, ExplanationKinds.RoadEvent, null, null, "Враховано підтверджену подію: міст Метро — ремонт."),
            new(Day1, ExplanationKinds.RoadEvent, 14, 1, "Олег, переїзд до №10: об'їзд мостом Патона."),
            new(Day1, ExplanationKinds.RoadEvent, 15, 1, "Олег, переїзд до №11: об'їзд."),          // той самий маршрут
            new(Day1, ExplanationKinds.RoadEvent, 16, 2, "Тарас, переїзд до №12: об'їзд."),
            new(Day2, ExplanationKinds.Outage, 21, 3, "№20 (9 поверх, 40 кг) поставлено на 09:10: світла немає 10:00–13:00."),
        };

        var report = ReportCalculator.BuildImpact(facts);

        Assert.Equal(new ImpactRowDto(Day1, MovedByOutage: 1, NotPlacedByOutage: 2, RoutesChangedByEvents: 2, RoadEvents: 1), report.Rows[0]);
        Assert.Equal(new ImpactRowDto(Day2, 1, 0, 0, 0), report.Rows[1]);
        Assert.Equal(new ImpactRowDto(null, 2, 2, 2, 1), report.Total);
    }

    // ---------- Виплати ----------

    [Fact]
    public void Payouts_TotalsPerCourier_PaidAndUnpaid()
    {
        var rows = new List<PayoutRowDto>
        {
            new(1, Day1, 1, "Олег", 40m, 10, 6m, 0, 570m, true, DateTime.UtcNow),
            new(2, Day2, 1, "Олег", 30m, 8, 3m, 0, 440m, false, null),
            new(3, Day1, 2, "Тарас", 20m, 6, 4m, 0, 310m, false, null),
        };

        var report = ReportCalculator.BuildPayouts(rows);

        Assert.Equal(new PayoutCourierTotalDto(1, "Олег", 2, 1010m, 570m, 440m), report.Totals[0]);
        Assert.Equal(new PayoutCourierTotalDto(2, "Тарас", 1, 310m, 0m, 310m), report.Totals[1]);
        Assert.Equal((1320m, 750m), (report.TotalAmount, report.UnpaidAmount));
    }

    // ---------- Google Maps ----------

    [Fact]
    public void MapsLinks_ShortRoute_IsOneLink()
    {
        var depot = new GeoStop(50.43m, 30.66m);
        var stops = Enumerable.Range(1, 3).Select(i => new GeoStop(50.4m + i / 100m, 30.5m)).ToList();

        var link = Assert.Single(GoogleMapsLinks.ForRoute(depot, stops));

        Assert.Equal("Увесь маршрут", link.Label);
        Assert.Contains("origin=50.43,30.66&destination=50.43,30.66", link.Url);
        Assert.Contains("waypoints=50.41,30.5%7C50.42,30.5%7C50.43,30.5", link.Url);
    }

    [Fact]
    public void MapsLinks_LongRoute_IsSplitIntoParts_OfAtMost9Waypoints()
    {
        var depot = new GeoStop(50.43m, 30.66m);
        var stops = Enumerable.Range(1, 12).Select(i => new GeoStop(50.4m, 30.4m + i / 100m)).ToList();

        var links = GoogleMapsLinks.ForRoute(depot, stops);

        Assert.Equal(["Зупинки 1–10", "Зупинки 10–12"], links.Select(l => l.Label));
        Assert.All(links, l => Assert.True(l.Url.Split("%7C").Length <= GoogleMapsLinks.MaxWaypoints));
        Assert.Contains("destination=50.4,30.5&", links[0].Url);   // перша частина закінчується на зупинці 10
        Assert.Contains("origin=50.4,30.5&destination=50.43,30.66", links[1].Url);   // друга — від неї до складу
    }

    // ---------- Експорт ----------

    private static ReportDocument SampleDocument() => new("Чиста вода", "Кур'єри", "01.12.2026 — 07.12.2026", new DateTime(2026, 12, 8, 9, 30, 0),
        ReportDocuments.Couriers(ReportCalculator.BuildCouriers([new(1, "Олег Сидоренко", Day1, true, 40.5m, 6m, 10, 1, 649m, 9m)])));

    [Fact]
    public void Excel_HasHeaderAndNumbersAsNumbers()
    {
        var bytes = new ReportExporter().ToExcel(SampleDocument());

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = workbook.Worksheet(1);
        Assert.Equal("Чиста вода", sheet.Cell(1, 1).GetString());
        Assert.Equal("Період: 01.12.2026 — 07.12.2026", sheet.Cell(3, 1).GetString());
        Assert.Equal("Олег Сидоренко", sheet.Cell(7, 1).GetString());
        Assert.Equal(40.5, sheet.Cell(7, 3).GetDouble());   // км — число, не текст
        Assert.Equal("Разом", sheet.Cell(8, 1).GetString());
    }

    [Fact]
    public void Pdf_IsGenerated()
    {
        var bytes = new ReportExporter().ToPdf(SampleDocument());

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }
}
