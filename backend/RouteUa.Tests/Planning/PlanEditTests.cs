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

// Ручне керування маршрутами: правила перевіряються, порушення — відмова (не виняток) з наслідками, «Все одно» — зберігається з позначкою.
public class PlanEditTests
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static DateOnly Today => KyivClock.Today;

    [Fact]
    public async Task Place_MovesStopToOtherCourier_PinsDecision_AndRecalculates()
    {
        var db = CreateDraft();

        var result = await Service(db).Place(Today, 102, new PlaceOrderDto { CourierId = Taras }, None);

        Assert.Null(result.Refusal);
        var stop = db.RouteStops.Single(s => s.OrderId == 102);
        Assert.Equal(TarasRoute, stop.RouteId);
        Assert.Equal("вручну", stop.ManualNote);
        Assert.Equal(Taras, db.Orders.Find(102)!.ForcedCourierId);
        Assert.Equal([1, 2], db.RouteStops.Where(s => s.RouteId == TarasRoute).Select(s => s.Sequence).OrderBy(s => s).ToList());
        Assert.Equal(db.Routes.Sum(r => r.PlannedKm), db.RoutePlans.Find(PlanId)!.OptimizedKm);
    }

    [Fact]
    public async Task Place_OutsideClientWindow_IsRefusedWithConsequence_ThenForced()
    {
        var db = CreateDraft();
        db.Orders.Find(102)!.WindowTo = new TimeOnly(8, 0);   // клієнт чекає до 08:00, а зміна з 09:00
        db.SaveChanges();
        var service = Service(db);

        var refused = await service.Place(Today, 102, new PlaceOrderDto { CourierId = Taras }, None);

        Assert.Equal(409, refused.Refusal!.StatusCode);
        Assert.True(refused.Refusal.CanForce);
        Assert.Contains(refused.Refusal.Details!, d => d.Contains("вікно клієнта — до 08:00"));
        Assert.Equal(OlehRoute, db.RouteStops.Single(s => s.OrderId == 102).RouteId);   // нічого не змінилося

        var forced = await service.Place(Today, 102, new PlaceOrderDto { CourierId = Taras, Force = true }, None);

        Assert.Null(forced.Refusal);
        Assert.StartsWith("вручну, всупереч правилу: поза вікном клієнта", db.RouteStops.Single(s => s.OrderId == 102).ManualNote);
    }

    [Fact]
    public async Task Remove_ThenUndo_RestoresRouteAndDecision()
    {
        var db = CreateDraft();
        var service = Service(db);

        await service.Remove(Today, 102, None);
        Assert.DoesNotContain(db.RouteStops, s => s.OrderId == 102);
        Assert.True(db.Orders.Find(102)!.ExcludedFromPlan);
        Assert.Contains(db.RouteExplanations, e => e.OrderId == 102 && e.Text.Contains("прибрано з маршруту вручну"));

        var undone = await service.Undo(Today, None);
        Assert.Null(undone.Refusal);
        Assert.Equal((OlehRoute, 2), (db.RouteStops.Single(s => s.OrderId == 102).RouteId, db.RouteStops.Single(s => s.OrderId == 102).Sequence));
        Assert.False(db.Orders.Find(102)!.ExcludedFromPlan);

        Assert.NotNull((await service.Undo(Today, None)).Refusal);   // ще раз скасовувати нічого
    }

    [Fact]
    public async Task Remove_LastStop_DeletesRoute()
    {
        var db = CreateDraft();
        await Service(db).Remove(Today, 103, None);
        Assert.Null(db.Routes.Find(TarasRoute));
    }

    [Fact]
    public async Task MoveToDate_ChangesOrderDate_AndUndoReturnsIt()
    {
        var db = CreateDraft();
        var service = Service(db);
        var tomorrow = Today.AddDays(1);

        await service.MoveToDate(Today, new MoveToDateDto { OrderIds = [102], NewDate = tomorrow }, None);
        Assert.Equal(tomorrow, db.Orders.Find(102)!.DeliveryDate);
        Assert.DoesNotContain(db.RouteStops, s => s.OrderId == 102);

        await service.Undo(Today, None);
        Assert.Equal(Today, db.Orders.Find(102)!.DeliveryDate);
        Assert.Contains(db.RouteStops, s => s.OrderId == 102 && s.RouteId == OlehRoute);
    }

    [Fact]
    public async Task DispatchedPlan_IsRefused_NotThrown()
    {
        var db = CreateDraft();
        db.RoutePlans.Find(PlanId)!.Status = PlanningService.DispatchedStatus;
        db.SaveChanges();

        var result = await Service(db).Place(Today, 102, new PlaceOrderDto { CourierId = Taras }, None);

        Assert.Equal(409, result.Refusal!.StatusCode);
        Assert.False(result.Refusal.CanForce);
    }

    // ---------- Правила ----------

    [Fact]
    public void Check_ExplainsConsequences_InPlainWords()
    {
        var order = PlanningTestData.Order(5, kg: 80, floor: 12, hasLift: true, outages: [new TimeRange(new TimeOnly(0, 0), new TimeOnly(23, 59))]);
        var route = RouteTimeline.Calculate(PlanningTestData.Courier(1, kg: 60, name: "Микола"), [PlanningTestData.Stop(1, order)],
            PlanningTestData.Uniform(2, 20), PlanningTestData.Settings);

        var texts = PlanEditRules.Check(route).Select(v => v.Text).ToList();

        Assert.Contains(texts, t => t.Contains("перевищення місткості") && t.Contains("на 20 кг"));
        Assert.Contains(texts, t => t.Contains("понесе 80 кг пішки на 12 поверх"));
    }

    [Fact]
    public void New_SkipsViolationsThatWereThereBefore()
    {
        RuleViolation[] before = [new("shift", 20, "", "")];
        Assert.Empty(PlanEditRules.New(before, [new("shift", 22, "", "")]));
        Assert.Single(PlanEditRules.New(before, [new("shift", 60, "", "")]));
        Assert.Single(PlanEditRules.New(before, [new("shift", 20, "", ""), new("light5", 0, "", "")]));
    }

    [Fact]
    public void Planner_RespectsForcedCourier_AndOnFootDecision()
    {
        var dark = new TimeRange(new TimeOnly(0, 0), new TimeOnly(23, 59));
        var stops = StopMerger.Merge([
            PlanningTestData.Order(1) with { ForcedCourierId = 2 },
            PlanningTestData.Order(2, kg: 40, floor: 9, hasLift: true, outages: [dark]) with { IgnoreLightRule = true },
            PlanningTestData.Order(3, kg: 40, floor: 9, hasLift: true, outages: [dark]),
        ]);
        var input = PlanningTestData.Input(stops, PlanningTestData.Courier(1), PlanningTestData.Courier(2));

        var result = RoutePlanner.BuildRoutes(input, PlanningTestData.Uniform(4, 10), []);

        Assert.Contains(result.Routes.Single(r => r.Courier.CourierId == 2).Stops, s => s.Stop.First.OrderId == 1);
        var onFoot = result.Routes.SelectMany(r => r.Stops).Single(s => s.Stop.First.OrderId == 2);
        Assert.True(onFoot.LiftWithoutPower);
        Assert.Contains(result.Explanations, e => e.OrderId == 2 && e.Text.Contains("Включено диспетчером всупереч правилу світла"));
        Assert.Equal(3, Assert.Single(result.Unplaced).Stop.First.OrderId);
    }

    // План із CourierTestData, але ще чернетка: Олег — №101, 102; Тарас — №103.
    private static TestDbContext CreateDraft()
    {
        var db = CreateDb();
        var business = db.Businesses.Find(TestData.BusinessA)!;
        (business.DepotLatitude, business.DepotLongitude, business.LiftFloorThreshold, business.LiftWeightThresholdKg) = (50.44m, 30.53m, 4, 10);
        foreach (var courier in db.Couriers) (courier.DefaultShiftStart, courier.DefaultShiftEnd) = (new TimeOnly(9, 0), new TimeOnly(18, 0));
        db.RoutePlans.Find(PlanId)!.Status = PlanningService.DraftStatus;
        db.SaveChanges();
        return db;
    }

    private static PlanEditService Service(TestDbContext db)
    {
        var user = new FakeCurrentUser { BusinessId = TestData.BusinessA };
        var loader = new PlanningDataLoader(db);
        var distances = new StraightLineDistanceProvider();
        return new PlanEditService(db, new PlanWorkspaceLoader(db, user, loader, distances), new PlanSaver(db, user),
            new PlanningQueryService(db, user, loader, distances, new OutageScheduleService(db, user, new ManualOutageProvider())));
    }
}
