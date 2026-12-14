using RouteUa.Application.Planning;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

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
