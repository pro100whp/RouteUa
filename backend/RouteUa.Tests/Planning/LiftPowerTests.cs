using RouteUa.Application.Planning;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Жорстке правило світла (частина B): «потрібен ліфт» — лише в час зі світлом, із запасом 15 хв до відключення.
public class LiftPowerTests
{
    private static TimeRange Range(int fromHour, int toHour) => new(new TimeOnly(fromHour, 0), new TimeOnly(toHour, 0));

    // Зупинка «потрібен ліфт»: 9 поверх, 40 кг, будинок з ліфтом.
    private static PlanningOrder LiftOrder(int id, TimeRange[] today, TimeRange[]? tomorrow = null) =>
        Order(id, floor: 9, kg: 40, hasLift: true, outages: today) with { TomorrowOutages = tomorrow };

    [Fact]
    public void LiftBlocked_RespectsFifteenMinuteMargin()
    {
        TimeRange[] outages = [Range(10, 11)];

        Assert.False(OutageRules.LiftBlocked(outages, 9 * 60, 9 * 60 + 45));   // кінець 09:45 + 15 хв = 10:00 — встигає
        Assert.True(OutageRules.LiftBlocked(outages, 9 * 60, 9 * 60 + 50));    // кінець 09:50 — менше 15 хв до відключення
        Assert.True(OutageRules.LiftBlocked(outages, 10 * 60 + 30, 10 * 60 + 40));   // під час відключення
        Assert.False(OutageRules.LiftBlocked(outages, 11 * 60, 11 * 60 + 10));       // одразу після
    }

    [Fact]
    public void LightWindows_CutMarginBeforeEachOutage()
    {
        var windows = OutageRules.LightWindows([Range(10, 12), Range(15, 16)], new TimeOnly(9, 0), new TimeOnly(18, 0));

        Assert.Equal(["09:00–09:45", "12:00–14:45", "16:00–18:00"], windows.Select(w => w.ToString()));
    }

    [Fact]
    public void Plan_NoLightWindow_UnplacedWithTomorrowSuggestion()
    {
        var stop = Stop(1, LiftOrder(1, [Range(8, 20)], tomorrow: [Range(9, 11)]));

        var result = RoutePlanner.BuildRoutes(Input([stop], Courier(1)), Uniform(2, 10), []);

        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(ExplanationKinds.Outage, unplaced.Kind);
        Assert.Contains("пропонуємо на завтра у 11:00–18:00", unplaced.Reason);
        Assert.Empty(result.Routes);
    }

    [Fact]
    public void Plan_NoLightWindow_TomorrowUnknown()
    {
        var stop = Stop(1, LiftOrder(1, [Range(8, 20)]));

        var result = RoutePlanner.BuildRoutes(Input([stop], Courier(1)), Uniform(2, 10), []);

        Assert.Contains("графік відключень на завтра ще невідомий", Assert.Single(result.Unplaced).Reason);
    }

    [Fact]
    public void Plan_WindowOutsideShifts_ReasonIsWindowNotLight()
    {
        // Вікно клієнта 19:00–21:00 після кінця змін — причина в цьому, а не у відключенні 08:00–10:00.
        var order = LiftOrder(1, [Range(8, 10)]) with { WindowFrom = new TimeOnly(19, 0), WindowTo = new TimeOnly(21, 0) };

        var result = RoutePlanner.BuildRoutes(Input([Stop(1, order)], Courier(1)), Uniform(2, 10), []);

        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(ExplanationKinds.Postponed, unplaced.Kind);
        Assert.StartsWith("вікно клієнта 19:00–21:00", unplaced.Reason);
    }

    [Fact]
    public void Assign_GoesToCourierWhoArrivesWithPower()
    {
        // Світла немає 09:00–11:00: перший кур'єр закінчує о 11:00, другий починає о 12:00 — лише він підходить.
        var stop = Stop(1, LiftOrder(1, [Range(9, 11)]));
        var early = Courier(1, end: new TimeOnly(11, 0));
        var late = Courier(2, start: new TimeOnly(12, 0));

        var result = RoutePlanner.BuildRoutes(Input([stop], early, late), Uniform(2, 10), []);

        var route = Assert.Single(result.Routes);
        Assert.Equal(late, route.Courier);
        Assert.False(route.Stops[0].LiftWithoutPower);
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public void Plan_StopWithoutLift_StaysWithInfoWarning()
    {
        // 2 поверх — ліфт не потрібен: зупинка лишається, світла немає — лише інформація.
        var stop = Stop(1, Order(1, floor: 2, kg: 40, hasLift: true, outages: Range(8, 20)));

        var result = RoutePlanner.BuildRoutes(Input([stop], Courier(1)), Uniform(2, 10), []);

        var timing = Assert.Single(Assert.Single(result.Routes).Stops);
        Assert.True(timing.NoPowerWarning);
        Assert.False(timing.LiftWithoutPower);
        Assert.Contains(result.Explanations, e => e.Text.StartsWith("ℹ️") && e.OrderId == 1);
    }
}
