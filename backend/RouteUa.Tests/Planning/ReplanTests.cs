using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Outages;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Outages;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Entities;
using RouteUa.Tests.TestHelpers;
using static RouteUa.Tests.CourierApp.CourierTestData;

namespace RouteUa.Tests.Planning;

public class ReplanTests
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly PlanningSettings Settings = new(4, 10);

    [Fact]
    public void CourierDroppedOut_StopsGoToAnotherCourier_WithReason()
    {
        var stops = new List<PlanningStop>
        {
            new(1, [Order(1, 50.45, 30.52)]),
            new(2, [Order(2, 50.44, 30.51)]),
        };
        var points = new List<GeoPoint> { new(50.45, 30.60), stops[0].Location, stops[1].Location, new(50.445, 30.515) };
        var matrix = StraightLineDistances.Build(points);
        var input = new ReplanInput(
            [new ReplanCourier(Courier(2, "Тарас", new TimeOnly(11, 0)), 3, "остання позиція")],
            [new ReplanStop(stops[0], 1), new ReplanStop(stops[1], 1)],
            new Dictionary<int, string> { [1] = "Олег", [2] = "Тарас" },
            Settings);

        var result = DayReplanner.Replan(input, matrix);

        Assert.Equal(2, result.Moves.Count);
        Assert.All(result.Moves, m => Assert.Equal((1, 2), (m.FromCourierId, m.ToCourierId)));
        Assert.Empty(result.Unplaced);
        Assert.Contains(result.Explanations, e => e.Text.Contains("передано від Олег до Тарас — Олег вибув сьогодні"));
        Assert.True(result.Routes.Single().Stops[0].ArrivalMinute >= 11 * 60);
    }

    [Fact]
    public void ClosedBridge_StopThatCannotBeReachedInWindow_IsMovedWithBridgeReason()
    {
        var stop = new PlanningStop(1, [Order(1, 50.45, 30.52, new TimeOnly(11, 0), new TimeOnly(11, 20))]);
        var points = new List<GeoPoint> { new(50.45, 30.60), stop.Location, new(50.44, 30.65), new(50.452, 30.522) };
        var matrix = StraightLineDistances.Build(points);
        var banks = new List<string> { "Left", "Right", "Left", "Right" };
        RiverCrossingRules.Apply(matrix, points, banks,
            [new BridgeStatus("міст Метро", new GeoPoint(50.444, 30.570), "High", "ремонт"),
             new BridgeStatus("Південний міст", new GeoPoint(50.394, 30.607), "Medium", "ДТП")]);
        var input = new ReplanInput(
            [new ReplanCourier(Courier(1, "Олег", new TimeOnly(11, 0)), 2, "остання позиція"),
             new ReplanCourier(Courier(2, "Тарас", new TimeOnly(11, 0)), 3, "остання позиція")],
            [new ReplanStop(stop, 1)],
            new Dictionary<int, string> { [1] = "Олег", [2] = "Тарас" },
            Settings);

        var result = DayReplanner.Replan(input, matrix);

        var move = Assert.Single(result.Moves);
        Assert.Equal(2, move.ToCourierId);
        Assert.Contains("міст Метро перекрито", move.Reason);
    }

    [Fact]
    public async Task Replan_DoesNotTouchFinishedStops_AndMovesStopsOfDroppedCourier()
    {
        var db = CreateReplanDb();
        var today = KyivClock.Today;
        var delivered = db.RouteStops.Find(OlehStop1)!;
        var before = (delivered.RouteId, delivered.Sequence, delivered.PlannedArrival, delivered.ActualArrival, delivered.ServiceMinutes);
        var historyBefore = db.OrderStatusHistories.Count(h => h.OrderId == 101);

        await Service(db).Run(today, new ReplanDto { DroppedCourierIds = [Oleh], DropReason = "зламалась машина" }, today.ToDateTime(new TimeOnly(11, 0)), None);

        var after = db.RouteStops.Find(OlehStop1)!;
        Assert.Equal(before, (after.RouteId, after.Sequence, after.PlannedArrival, after.ActualArrival, after.ServiceMinutes));
        Assert.Equal(historyBefore, db.OrderStatusHistories.Count(h => h.OrderId == 101));

        var moved = db.RouteStops.Find(OlehStop2)!;
        Assert.Equal(TarasRoute, moved.RouteId);
        Assert.True(moved.PlannedArrival >= today.ToDateTime(new TimeOnly(11, 0)));
        Assert.Equal([1, 2], db.RouteStops.Where(s => s.RouteId == TarasRoute).Select(s => s.Sequence).OrderBy(s => s).ToList());

        var olehRoute = db.Routes.Find(OlehRoute)!;
        Assert.NotNull(olehRoute.ActualEnd);
        Assert.Equal(new TimeOnly(11, 0), db.CourierShifts.Single(s => s.CourierId == Oleh && s.ShiftDate == today).EndTime);
        Assert.Equal("зламалась машина", db.CourierShifts.Single(s => s.CourierId == Oleh && s.ShiftDate == today).DropReason);
        Assert.Contains(db.RouteExplanations, e => e.Kind == "Replan" && e.Text.Contains("№102: передано від Олег до Тарас — Олег вибув сьогодні"));
    }

    [Fact]
    public async Task Replan_StopWhereCourierIsOnSite_StaysAsIs()
    {
        var db = CreateReplanDb();
        var today = KyivClock.Today;
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = 103, OrderStatusId = 7, ChangedAt = DateTime.UtcNow.AddMinutes(-5) });
        db.SaveChanges();
        var before = db.RouteStops.Find(TarasStop)!.PlannedArrival;

        await Service(db).Run(today, new ReplanDto { DroppedCourierIds = [Oleh] }, today.ToDateTime(new TimeOnly(11, 0)), None);

        var onSite = db.RouteStops.Find(TarasStop)!;
        Assert.Equal((TarasRoute, 1, before), (onSite.RouteId, onSite.Sequence, onSite.PlannedArrival));
        Assert.Equal(2, db.RouteStops.Find(OlehStop2)!.Sequence);
        Assert.Contains(db.RouteExplanations, e => e.Text.Contains("Тарас продовжує з 11:00, звідки: зараз на зупинці №103"));
    }

    [Fact]
    public async Task Replan_WhenNobodyIsOnShift_KeepsPlan()
    {
        var db = CreateReplanDb();
        var today = KyivClock.Today;

        await Service(db).Run(today, new ReplanDto(), today.ToDateTime(new TimeOnly(23, 30)), None).Refused(409);

        db.ChangeTracker.Clear();
        Assert.Equal(3, db.RouteStops.Count());
    }

    [Fact]
    public async Task Replan_DraftPlan_IsRejected()
    {
        var db = CreateReplanDb();
        db.RoutePlans.Find(PlanId)!.Status = "Draft";
        db.SaveChanges();
        var today = KyivClock.Today;

        await Service(db).Run(today, new ReplanDto(), today.ToDateTime(new TimeOnly(11, 0)), None).Refused(409);
    }

    private static TestDbContext CreateReplanDb()
    {
        var db = CreateDb();
        var today = KyivClock.Today;
        var business = db.Businesses.Find(TestData.BusinessA)!;
        (business.DepotLatitude, business.DepotLongitude) = (50.44m, 30.53m);
        business.LiftFloorThreshold = 4;
        business.LiftWeightThresholdKg = 10;
        foreach (var courierId in new[] { Oleh, Taras })
            db.CourierShifts.Add(new CourierShift { CourierId = courierId, ShiftDate = today, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(18, 0), IsWorking = true });
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = 101, OrderStatusId = 4, ChangedAt = DateTime.UtcNow.AddHours(-1) });
        db.RouteStops.Find(OlehStop1)!.ActualArrival = today.ToDateTime(new TimeOnly(9, 35));
        db.SaveChanges();
        return db;
    }

    private static ReplanService Service(TestDbContext db)
    {
        var user = new FakeCurrentUser { BusinessId = TestData.BusinessA };
        var loader = new PlanningDataLoader(db);
        var distances = new StraightLineDistanceProvider();
        return new ReplanService(db, user, loader, distances, new PlanningQueryService(db, user, loader, distances, new OutageScheduleService(db, user, new ManualOutageProvider())));
    }

    private static PlanningOrder Order(int id, double latitude, double longitude, TimeOnly? from = null, TimeOnly? to = null) =>
        new(id, id, $"адреса {id}", new GeoPoint(latitude, longitude), "Right", 1, true, 20, 1, from, to, []);

    private static PlanningCourier Courier(int id, string name, TimeOnly start) =>
        new(id, name, id, "Бус", 1000, 50, start, new TimeOnly(18, 0));
}
