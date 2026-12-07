using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Балансування навантаження між кур'єрами (режим Balanced).
public class WorkloadBalancerTests
{
    private static double Duration(CourierRoute route, TravelMatrix matrix) =>
        RouteTimeline.Calculate(route.Courier, route.Stops, matrix, Settings).TotalMinutes;

    private static double TotalKm(IEnumerable<CourierRoute> routes, TravelMatrix matrix) =>
        routes.Sum(r => RouteTimeline.Calculate(r.Courier, r.Stops, matrix, Settings).TotalKm);

    // Усі 8 зупинок в одного кур'єра, другий без роботи — класичний перекіс жадібного розподілу.
    private static (List<CourierRoute> Routes, TravelMatrix Matrix) Skewed()
    {
        var stops = Enumerable.Range(1, 8).Select(i => Stop(i, Order(i))).ToList();
        var busy = new CourierRoute(Courier(1)) { Stops = stops };
        var idle = new CourierRoute(Courier(2));
        return ([busy, idle], Uniform(9, 10));
    }

    [Fact]
    public void Balance_ReducesSpreadBetweenLongestAndShortest()
    {
        var (routes, matrix) = Skewed();
        var spreadBefore = routes.Max(r => Duration(r, matrix)) - routes.Min(r => Duration(r, matrix));

        var summary = WorkloadBalancer.Balance(routes, matrix, Settings);

        var spreadAfter = routes.Max(r => Duration(r, matrix)) - routes.Min(r => Duration(r, matrix));
        Assert.NotEmpty(summary.Moves);
        Assert.True(spreadAfter < spreadBefore, $"розкид {spreadAfter} мав зменшитися від {spreadBefore}");
        Assert.True(summary.LongestAfterMinutes < summary.LongestBeforeMinutes);
        Assert.All(summary.Moves, m => Assert.Equal(2, m.ToCourier.CourierId));
        Assert.Equal(8, routes.Sum(r => r.Stops.Count));   // жодна зупинка не загубилася
    }

    [Fact]
    public void Balance_TotalKmGrowsAtMostFifteenPercent()
    {
        var (routes, matrix) = Skewed();
        var kmBefore = TotalKm(routes, matrix);

        var summary = WorkloadBalancer.Balance(routes, matrix, Settings);

        Assert.True(TotalKm(routes, matrix) <= kmBefore * (1 + WorkloadBalancer.MaxExtraKmShare) + 1e-9);
        Assert.Equal(kmBefore, summary.KmBefore, 6);
    }

    [Fact]
    public void Balance_DoesNotPushTargetOutOfItsShift()
    {
        // Другий кур'єр працює лише 20 хв — одна зупинка (10 + 5 + 10 хв) у його зміну не влазить.
        var stops = Enumerable.Range(1, 6).Select(i => Stop(i, Order(i))).ToList();
        var busy = new CourierRoute(Courier(1)) { Stops = stops };
        var shortShift = new CourierRoute(Courier(2, start: new TimeOnly(9, 0), end: new TimeOnly(9, 20)));

        var summary = WorkloadBalancer.Balance([busy, shortShift], Uniform(7, 10), Settings);

        Assert.Empty(summary.Moves);
        Assert.Empty(shortShift.Stops);
    }

    [Fact]
    public void BuildRoutes_EconomyMode_SkipsBalancing()
    {
        var stops = Enumerable.Range(1, 6).Select(i => Stop(i, Order(i))).ToList();
        var economy = Settings with { BalanceMode = BalanceModes.Economy };

        var result = RoutePlanner.BuildRoutes(Input(economy, stops, Courier(1), Courier(2)), Uniform(7, 10), []);

        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.Balance && e.Text.Contains("Економія"));
        Assert.DoesNotContain(result.Explanations, e => e.Kind == ExplanationKinds.Balance && e.OrderId != null);
    }
}

// Зміни кур'єрів: хто працює, у які години і на якій машині.
public class CourierShiftTests
{
    private static readonly TimeOnly Noon = new(12, 0);

    [Fact]
    public void BuildRoutes_CourierWorksOnlyWithinHisShift()
    {
        var stops = Enumerable.Range(1, 5).Select(i => Stop(i, Order(i))).ToList();
        var denys = Courier(1, start: Noon, end: Six);

        var route = Assert.Single(RoutePlanner.BuildRoutes(Input(stops, denys), Uniform(6, 15), []).Routes);

        Assert.Equal(12 * 60, route.StartMinute);
        Assert.All(route.Stops, s => Assert.True(s.ArrivalMinute >= 12 * 60));
        Assert.True(route.EndMinute <= 18 * 60);
    }

    [Fact]
    public void BuildRoutes_MorningWindow_GoesToCourierWhoWorksInTheMorning()
    {
        var morning = Stop(1, Order(1, from: new TimeOnly(9, 0), to: new TimeOnly(11, 0)));
        var afternoonOnly = RoutePlanner.BuildRoutes(Input([morning], Courier(1, start: Noon)), Uniform(2, 10), []);
        Assert.Single(afternoonOnly.Unplaced);   // кур'єр з 12:00 у вікно 09–11 не встигне

        var both = RoutePlanner.BuildRoutes(Input([morning], Courier(1, start: Noon), Courier(2)), Uniform(2, 10), []);
        Assert.Empty(both.Unplaced);
        Assert.Equal(2, Assert.Single(both.Routes).Courier.CourierId);
    }

    private static CourierDay Day(int id, bool working = true, int? vehicleId = null, int from = 9, int to = 18) =>
        new(id, $"Кур'єр {id}", working, new TimeOnly(from, 0), new TimeOnly(to, 0), vehicleId, false);

    private static readonly List<PlanningVehicle> Vehicles =
    [
        new(10, "Бус", 1200, 60),
        new(20, "Легковик", 350, 15),
    ];

    [Fact]
    public void Resolve_NotWorkingCourier_IsExcluded()
    {
        var couriers = WorkingCouriers.Resolve([Day(1), Day(2, working: false)], Vehicles, []);
        Assert.Equal([1], couriers.Select(c => c.CourierId));
    }

    [Fact]
    public void Resolve_UsesShiftHoursAndAssignedVehicle_OthersGetLargestFree()
    {
        var couriers = WorkingCouriers.Resolve([Day(1), Day(2, vehicleId: 10, from: 12)], Vehicles, []);

        var second = couriers.Single(c => c.CourierId == 2);
        Assert.Equal(10, second.VehicleId);
        Assert.Equal(new TimeOnly(12, 0), second.ShiftStart);
        Assert.Equal(20, couriers.Single(c => c.CourierId == 1).VehicleId);   // бус зайнятий — легковик
    }

    [Fact]
    public void Resolve_NoFreeVehicle_CourierSkippedWithNote()
    {
        var notes = new List<PlanExplanation>();
        var couriers = WorkingCouriers.Resolve([Day(1), Day(2), Day(3)], Vehicles, notes);

        Assert.Equal(2, couriers.Count);
        Assert.Contains(notes, n => n.Text.Contains("Кур'єр 3") && n.Text.Contains("немає вільного транспорту"));
    }

    [Fact]
    public void Resolve_SameVehicleInDifferentHours_BothWork()
    {
        var couriers = WorkingCouriers.Resolve([Day(1, vehicleId: 20, to: 12), Day(2, vehicleId: 20, from: 12)], Vehicles, []);
        Assert.All(couriers, c => Assert.Equal(20, c.VehicleId));
    }

    [Fact]
    public void FindVehicleConflict_OverlappingShiftsOnSameVehicle()
    {
        Assert.NotNull(WorkingCouriers.FindVehicleConflict([Day(1, vehicleId: 20), Day(2, vehicleId: 20, from: 12)]));
        Assert.Null(WorkingCouriers.FindVehicleConflict([Day(1, vehicleId: 20, to: 12), Day(2, vehicleId: 20, from: 12)]));
        Assert.Null(WorkingCouriers.FindVehicleConflict([Day(1, vehicleId: 20), Day(2, working: false, vehicleId: 20)]));
    }
}
