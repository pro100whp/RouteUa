using RouteUa.Application.Planning;
using Xunit.Abstractions;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Рівномірне навантаження кур'єрів (етап 12, розділ Л): локальний пошук із ціною «км + λ × нерівномірність».
public class PlanBalanceTests(ITestOutputHelper output)
{
    private static double Spread(PlanningResult result) => result.Balance.SpreadAfter;

    private static PlanningSettings Priority(int value) => Dec14Scenario.Settings with { BalancePriority = value };

    [Fact]
    public void Dec14_SpreadIsAtMost15Percent()
    {
        var result = Dec14Scenario.Plan();
        foreach (var r in result.Routes)
            output.WriteLine($"{r.Courier.CourierName}: {r.Stops.Count} зуп., {r.Trips} рейс., {r.TotalKm:0.0} км, робота {r.WorkMinutes:0} хв, " +
                             $"чекання {r.WaitMinutes:0} хв, {r.Utilization * 100:0}% зміни, {RouteTimeline.FormatMinute(r.StartMinute)}–{RouteTimeline.FormatMinute(r.EndMinute)}");
        output.WriteLine($"розкид {result.Balance.SpreadBefore:0.0} → {Spread(result):0.0}%, км {result.Balance.KmBefore:0.0} → {result.Balance.KmAfter:0.0}, " +
                         $"наївний {result.Metrics.NaiveKm:0.0}");
        foreach (var e in result.Explanations) output.WriteLine($"[{e.Kind}] {e.Text}");

        Assert.Equal(4, result.Routes.Count);
        Assert.True(Spread(result) <= 15, $"розкид {Spread(result):0.0}%");
    }

    [Fact]
    public void ZeroPriority_GivesFewestKm_HighPriority_GivesSmallerSpread()
    {
        var economy = Dec14Scenario.Plan(Priority(0));
        var normal = Dec14Scenario.Plan(Priority(75));
        var equal = Dec14Scenario.Plan(Priority(100));
        output.WriteLine($"0: {economy.Metrics.OptimizedKm:0.0} км, {Spread(economy):0.0}% | 75: {normal.Metrics.OptimizedKm:0.0} км, {Spread(normal):0.0}% | " +
                         $"100: {equal.Metrics.OptimizedKm:0.0} км, {Spread(equal):0.0}%");

        Assert.True(economy.Metrics.OptimizedKm <= normal.Metrics.OptimizedKm);
        Assert.True(economy.Metrics.OptimizedKm <= equal.Metrics.OptimizedKm);
        Assert.True(Spread(normal) < Spread(economy));
        Assert.True(Spread(equal) < Spread(economy));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(100)]
    public void LocalSearch_NeverBreaksHardRules(int priority)
    {
        var result = Dec14Scenario.Plan(Priority(priority));

        Assert.All(result.Routes, r =>
        {
            Assert.Equal(0, r.Violations);
            Assert.True(r.EndMinute <= RouteTimeline.ToMinutes(r.Courier.ShiftEnd));
            Assert.All(r.Stops, s => Assert.False(s.WindowViolated || s.LiftWithoutPower));
        });
        // Жодне замовлення не загубилося і не подвоїлося.
        var orders = result.Routes.SelectMany(r => r.Stops).SelectMany(s => s.Stop.Orders)
            .Concat(result.Unplaced.SelectMany(u => u.Stop.Orders)).Select(o => o.OrderId).ToList();
        Assert.Equal(23, orders.Count);
        Assert.Equal(23, orders.Distinct().Count());
    }

    [Fact]
    public void SameInput_SamePlan()
    {
        string Describe(PlanningResult plan) => string.Join(" | ", plan.Routes.Select(r =>
            $"{r.Courier.CourierId}: {string.Join(",", r.Stops.Select(s => $"{s.Stop.OrderNumbers}@{s.ArrivalMinute:0.00}"))}"));

        Assert.Equal(Describe(Dec14Scenario.Plan()), Describe(Dec14Scenario.Plan()));
    }

    [Fact]
    public void IdleCourier_IsLoaded_WhenThereIsWorkForHim()
    {
        // 8 однакових зупинок: мінімум км — один кур'єр, а рівномірно — обидва приблизно порівну.
        var stops = Enumerable.Range(1, 8).Select(i => Stop(i, Order(i))).ToList();

        var balanced = RoutePlanner.BuildRoutes(Input(stops, Courier(1), Courier(2)), Uniform(9, 10), []);
        var economy = RoutePlanner.BuildRoutes(Input(Settings with { BalancePriority = 0 }, stops, Courier(1), Courier(2)), Uniform(9, 10), []);

        Assert.Equal([4, 4], balanced.Routes.Select(r => r.Stops.Count));
        Assert.Single(economy.Routes);
        Assert.Contains(balanced.Explanations, e => e.Kind == ExplanationKinds.Balance && e.OrderId != null && e.Text.Contains("для рівномірності"));
        Assert.Contains(economy.Explanations, e => e.Kind == ExplanationKinds.Idle && e.Text.Contains("менше км"));
    }

    [Fact]
    public void SeveralIdleCouriers_AreAllLoaded_EvenIfOneMoveAloneDoesNotPay()
    {
        // Усі 12 зупинок поруч, але далеко від складу (20 хв). Передати одну зупинку одному з трьох вільних невигідно:
        // інші двоє все одно без роботи, тож розкид майже не зменшиться. А завантажити всіх разом — вигідно.
        var minutes = new double[13, 13];
        for (var i = 0; i < 13; i++)
        for (var j = 0; j < 13; j++)
            minutes[i, j] = i == j ? 0 : i == 0 || j == 0 ? 20 : 5;
        var stops = Enumerable.Range(1, 12).Select(i => Stop(i, Order(i))).ToList();

        var result = RoutePlanner.BuildRoutes(Input(stops, Courier(1), Courier(2), Courier(3), Courier(4)), FromMinutes(minutes), []);

        Assert.Equal([3, 3, 3, 3], result.Routes.Select(r => r.Stops.Count));
    }

    [Fact]
    public void DifferentShifts_AreComparedByShare_NotByHours()
    {
        // Другий працює удвічі менше — і роботи має отримати приблизно удвічі менше.
        var stops = Enumerable.Range(1, 12).Select(i => Stop(i, Order(i))).ToList();
        var half = Courier(2, start: new TimeOnly(13, 30));

        var routes = RoutePlanner.BuildRoutes(Input(stops, Courier(1), half), Uniform(13, 10), []).Routes;

        Assert.Equal(8, routes.Single(r => r.Courier.CourierId == 1).Stops.Count);
        Assert.Equal(4, routes.Single(r => r.Courier.CourierId == 2).Stops.Count);
    }

    [Fact]
    public void CourierWhoCannotCarryAnything_DoesNotCountAsUnbalanced()
    {
        var stops = Enumerable.Range(1, 4).Select(i => Stop(i, Order(i, kg: 100))).ToList();

        var result = RoutePlanner.BuildRoutes(Input(stops, Courier(1), Courier(2, kg: 60)), Uniform(5, 10), []);

        Assert.Equal(0, result.Balance.SpreadAfter);
        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.IdleImpossible && e.CourierId == 2 && e.Text.Contains("завеликі"));
    }
}
