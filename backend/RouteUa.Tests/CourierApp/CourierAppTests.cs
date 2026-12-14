using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Services.Reports;
using RouteUa.Application.Couriers;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Services;
using RouteUa.Tests.TestHelpers;
using static RouteUa.Tests.CourierApp.CourierTestData;

namespace RouteUa.Tests.CourierApp;

// Застосунок кур'єра: доступ лише до свого маршруту, переходи статусів, завершення маршруту й виплата.
public class CourierAppTests
{
    private static readonly CancellationToken None = CancellationToken.None;

    // ---------- Доступ ----------

    [Fact]
    public async Task GetToday_ReturnsOnlyMyRoute()
    {
        var db = CreateDb();

        var today = await ServicesFor(db, AsCourier(Oleh)).Route.GetToday(None);

        Assert.Equal(OlehRoute, today.Route!.Id);
        Assert.Equal([OlehStop1, OlehStop2], today.Route.Stops.Select(s => s.Id));
        Assert.True(today.Route.Stops[1].NeedsLift);
        Assert.Equal("Planned", today.Route.Stops[0].StatusCode);
    }

    [Fact]
    public async Task GetToday_DraftPlan_IsNotShownToCourier()
    {
        var db = CreateDb();
        db.RoutePlans.Find(PlanId)!.Status = "Draft";
        db.SaveChanges();

        var today = await ServicesFor(db, AsCourier(Oleh)).Route.GetToday(None);

        Assert.Null(today.Route);
    }

    [Fact]
    public async Task StopOfAnotherCourier_IsNotFound()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;

        await Assert.ThrowsAsync<NotFoundException>(() => stops.MarkArrived(TarasStop, new CourierStopActionDto(), None));
        await Assert.ThrowsAsync<NotFoundException>(() => stops.MarkDelivered(TarasStop, new CourierStopActionDto(), None));
        Assert.Equal(2, db.OrderStatusHistories.Count(h => h.OrderId == 103));   // статус чужої зупинки не змінено
    }

    [Fact]
    public async Task NoteForAddressOutsideMyRoutes_IsNotFound()
    {
        var db = CreateDb();
        var activity = ServicesFor(db, AsCourier(Oleh)).Activity;

        await Assert.ThrowsAsync<NotFoundException>(() =>
            activity.AddNote(TarasAddress, new AddressNoteCreateDto { Text = "код 1234" }, None));
    }

    [Fact]
    public async Task UserWithoutCourier_IsForbidden()
    {
        var db = CreateDb();
        var dispatcher = new FakeCurrentUser { UserId = 1, Role = "Dispatcher", BusinessId = TestData.BusinessA, CourierId = null };

        await Assert.ThrowsAsync<ForbiddenException>(() => ServicesFor(db, dispatcher).Route.GetToday(None));
    }

    [Fact]
    public async Task NoteFromOneCourier_IsVisibleToAnotherCourierOfBusiness()
    {
        var db = CreateDb();
        // Тарас теж їде на адресу 1 (інше замовлення того ж будинку).
        db.RouteStops.Add(new Domain.Entities.RouteStop { Id = 2002, RouteId = TarasRoute, OrderId = 202, Sequence = 2 });
        db.Orders.Add(new Domain.Entities.Order { Id = 202, BusinessId = TestData.BusinessA, CustomerAddressId = TestData.CustomerAddressA, DeliveryDate = Application.Services.KyivClock.Today, Source = "Manual" });
        db.SaveChanges();

        await ServicesFor(db, AsCourier(Oleh)).Activity.AddNote(OlehAddress, new AddressNoteCreateDto { Text = "Вхід з двору" }, None);
        var today = await ServicesFor(db, AsCourier(Taras)).Route.GetToday(None);

        var note = Assert.Single(today.Route!.Stops.Single(s => s.Id == 2002).Notes);
        Assert.Equal("Вхід з двору", note.Text);
        Assert.Equal("Олег", note.CourierName);
    }

    // ---------- Переходи статусів ----------

    [Fact]
    public async Task Arrived_ThenDelivered_WritesHistory()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;

        await stops.MarkArrived(OlehStop1, new CourierStopActionDto(), None).Ok();
        var today = await stops.MarkDelivered(OlehStop1, new CourierStopActionDto { Latitude = 50.45m, Longitude = 30.52m }, None).Ok();

        var codes = await db.OrderStatusHistories.Where(h => h.OrderId == 101)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).Select(h => h.OrderStatus.Code).ToListAsync();
        Assert.Equal(["New", "Planned", "Arrived", "Delivered"], codes);
        Assert.Equal("Delivered", today.Route!.Stops[0].StatusCode);
        var stop = db.RouteStops.Find(OlehStop1)!;
        Assert.NotNull(stop.ActualArrival);
        Assert.Equal(50.45m, stop.DeliveredLatitude);
        Assert.Single(db.CourierLocations.Where(l => l.EventType == "Status" && l.CourierId == Oleh));
    }

    [Fact]
    public async Task RepeatedDelivered_DoesNotDuplicateHistory()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;

        await stops.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();
        await stops.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();   // повтор з офлайн-черги

        Assert.Equal(3, db.OrderStatusHistories.Count(h => h.OrderId == 101));
    }

    [Fact]
    public async Task FailedAfterDelivered_IsConflict()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;
        await stops.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();

        await stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NotHome" }, None).Refused(409);
    }

    [Fact]
    public async Task Failed_RequiresKnownReason_AndStoresItInHistory()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;

        await stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "Weather" }, None).Refused(400);
        var today = await stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NotHome", Comment = "телефон вимкнено" }, None).Ok();

        Assert.Equal("Failed", today.Route!.Stops[0].StatusCode);
        // Етап 11: до причини дописується, що буде повторна спроба (і на яку дату).
        Assert.Equal($"Не вдалося: немає вдома — телефон вимкнено · повторна спроба 1 — {KyivClock.Today.AddDays(1):dd.MM}",
            today.Route.Stops[0].StatusReason);
    }

    [Theory]
    [InlineData("Planned", StopAction.Arrived, "Arrived", false)]
    [InlineData("Planned", StopAction.Delivered, "Delivered", false)]
    [InlineData("Arrived", StopAction.Failed, "Failed", false)]
    [InlineData("InDelivery", StopAction.Delivered, "Delivered", false)]   // «На місці» до етапу 10
    [InlineData("Arrived", StopAction.Arrived, null, false)]       // повтор — без змін
    [InlineData("InDelivery", StopAction.Arrived, null, false)]
    [InlineData("Delivered", StopAction.Delivered, null, false)]   // повтор — без змін
    [InlineData("Delivered", StopAction.Failed, null, true)]
    [InlineData("Failed", StopAction.Delivered, null, true)]
    [InlineData("Cancelled", StopAction.Delivered, null, true)]
    [InlineData("New", StopAction.Arrived, null, true)]
    public void StopTransitions_FollowRules(string current, StopAction action, string? expected, bool isError)
    {
        var result = StopTransitions.Apply(current, action);

        Assert.Equal(expected, result.NewStatus);
        Assert.Equal(isError, result.Error != null);
    }

    // ---------- Завершення маршруту й виплата ----------

    [Fact]
    public async Task LastStop_CompletesRoute_AndCalculatesPayout()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;
        var firstAction = DateTime.UtcNow.AddHours(-2);
        var lastAction = DateTime.UtcNow.AddHours(-1);

        await stops.MarkDelivered(OlehStop1, new CourierStopActionDto { OccurredAt = firstAction }, None).Ok();
        Assert.Null(db.Routes.Find(OlehRoute)!.ActualEnd);   // ще не всі зупинки
        var today = await stops.MarkFailed(OlehStop2, new CourierFailDto { Reason = "Refused", OccurredAt = lastAction }, None).Ok();

        // Виїзд = перша дія − 30 хв дороги до першої точки; повернення = остання дія + 30 хв до складу → 2 год.
        var payout = today.Route!.Payout!;
        Assert.Equal(20m, payout.Km);
        Assert.Equal(1, payout.Deliveries);   // друга зупинка «Не вдалося» — не оплачується
        Assert.Equal(1, payout.Failed);
        Assert.Equal(2m, payout.Hours);
        Assert.Equal(20 * 8 + 1 * 25 + 2 * 50, payout.Amount);   // 285 грн
        Assert.NotNull(today.Route.ActualEnd);
        Assert.Single(db.CourierPayouts);
        Assert.Equal("Dispatched", db.RoutePlans.Find(PlanId)!.Status);   // маршрут Тараса ще не завершено
    }

    [Fact]
    public async Task AllRoutesFinished_CompletesPlan()
    {
        var db = CreateDb();
        await ServicesFor(db, AsCourier(Taras)).Stops.MarkDelivered(TarasStop, new CourierStopActionDto(), None).Ok();
        var oleh = ServicesFor(db, AsCourier(Oleh)).Stops;
        await oleh.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();
        await oleh.MarkDelivered(OlehStop2, new CourierStopActionDto(), None).Ok();

        Assert.Equal("Completed", db.RoutePlans.Find(PlanId)!.Status);
        Assert.Equal(2, db.CourierPayouts.Count());
    }

    [Fact]
    public async Task Location_IsIgnoredAfterRouteCompleted()
    {
        var db = CreateDb();
        var services = ServicesFor(db, AsCourier(Taras));
        var position = new CourierLocationDto { Latitude = 50.4m, Longitude = 30.5m, EventType = "Periodic" };

        Assert.True(await services.Activity.SaveLocation(position, None).Ok());
        await services.Stops.MarkDelivered(TarasStop, new CourierStopActionDto(), None).Ok();

        Assert.False(await services.Activity.SaveLocation(position, None).Ok());
        Assert.Single(db.CourierLocations);
    }

    [Fact]
    public async Task PayAll_MarksOnlyUnpaidPayoutsOfOwnBusiness()
    {
        var db = CreateDb();
        await ServicesFor(db, AsCourier(Taras)).Stops.MarkDelivered(TarasStop, new CourierStopActionDto(), None).Ok();
        var payout = db.CourierPayouts.Single();
        var dto = new PayoutsPayDto { Ids = [payout.Id] };

        var stranger = await new ReportService(db, new FakeCurrentUser { BusinessId = TestData.BusinessB }).PayAll(dto, None);
        var owner = new ReportService(db, new FakeCurrentUser { BusinessId = TestData.BusinessA });
        var first = await owner.PayAll(dto, None);
        var second = await owner.PayAll(dto, None);   // повторне натискання нічого не змінює

        Assert.Equal((0, 1, 0), (stranger.Count, first.Count, second.Count));
        Assert.Equal(payout.Amount, first.Amount);
        Assert.True(payout.IsPaid);
        Assert.NotNull(payout.PaidAt);
    }

    [Fact]
    public void PayoutCalculator_SumsAllRates()
    {
        var rates = new PayoutRates(PerKm: 8, PerDelivery: 25, PerHour: 60);
        var start = new DateTime(2026, 12, 10, 9, 0, 0);

        var result = PayoutCalculator.Calculate(rates, km: 42.345m, deliveries: 11, start, start.AddMinutes(330));

        Assert.Equal(42.35m, result.Km);
        Assert.Equal(5.5m, result.Hours);
        Assert.Equal(42.35m * 8 + 11 * 25 + 5.5m * 60, result.Amount);   // 338.80 + 275 + 330 = 943.80

        // Два замовлення ніс пішки, разом 15 поверхів × 5 грн.
        var onFoot = PayoutCalculator.Calculate(rates with { PerFloorOnFoot = 5 }, km: 42.345m, deliveries: 11, start, start.AddMinutes(330), floorsOnFoot: 15);
        Assert.Equal(result.Amount + 75, onFoot.Amount);
    }

    [Fact]
    public void PayoutCalculator_UnusedRatesAreZero_AndNegativeTimeGivesZeroHours()
    {
        var start = new DateTime(2026, 12, 10, 12, 0, 0);

        var result = PayoutCalculator.Calculate(new PayoutRates(0, 30, 0), km: 15, deliveries: 4, start, start.AddHours(-1));

        Assert.Equal(0m, result.Hours);
        Assert.Equal(120m, result.Amount);
    }
}
