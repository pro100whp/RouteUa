using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Notifications;
using RouteUa.Application.Services.Orders;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Services.RecurringOrders;
using RouteUa.Domain.Entities;
using RouteUa.Tests.TestHelpers;
using static RouteUa.Tests.CourierApp.CourierTestData;

namespace RouteUa.Tests.Services;

// Повторні спроби невдалих доставок, регулярні замовлення без дублів, сповіщення клієнтам.
public class RetryAndRecurringTests
{
    private static readonly CancellationToken None = CancellationToken.None;

    // ---------- Повторні спроби ----------

    [Fact]
    public async Task Failed_CreatesRetryForTomorrow_WithSameItemsAndReason()
    {
        var db = CreateDb();

        await ServicesFor(db, AsCourier(Oleh)).Stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NotHome" }, None).Ok();

        var retry = Assert.Single(db.Orders.Where(o => o.RetryOfOrderId == 101));
        Assert.Equal((KyivClock.Today.AddDays(1), "Retry", 1), (retry.DeliveryDate, retry.Source, retry.RetryNumber));
        Assert.Equal("Повторна спроба 1 з 2 — №101: немає вдома", retry.Comment);
        Assert.Equal([(TestData.ProductWaterA, 1, 120m)], db.OrderItems.Where(i => i.OrderId == retry.Id).Select(i => new { i.ProductId, i.Quantity, i.UnitPrice })
            .AsEnumerable().Select(i => (i.ProductId, i.Quantity, i.UnitPrice)));
        Assert.Equal(1, db.OrderStatusHistories.Single(h => h.OrderId == retry.Id).OrderStatusId);   // «Нове» — кандидат на планування
        Assert.NotNull(retry.TrackingToken);
    }

    [Fact]
    public async Task Failed_RepeatedFromOfflineQueue_DoesNotDuplicateRetry()
    {
        var db = CreateDb();
        var stops = ServicesFor(db, AsCourier(Oleh)).Stops;

        await stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NotHome" }, None).Ok();
        await stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NotHome" }, None).Ok();

        Assert.Single(db.Orders.Where(o => o.RetryOfOrderId == 101));
    }

    [Fact]
    public async Task Failed_AfterTwoRetries_NeedsDispatcherAttention_NoNewOrder()
    {
        var db = CreateDb();
        db.Orders.Find(101)!.RetryNumber = 2;   // це вже друга повторна спроба
        db.SaveChanges();
        var ordersBefore = db.Orders.Count();

        var today = await ServicesFor(db, AsCourier(Oleh)).Stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NoAccess" }, None).Ok();

        Assert.Equal(ordersBefore, db.Orders.Count());
        Assert.Contains("потребує уваги диспетчера", today.Route!.Stops[0].StatusReason);
    }

    // Замовлення 101 — остання спроба: 102 → 101 (кожна повторна спроба — окреме замовлення).
    private static async Task<(TestDbContext Db, OrderService Orders)> WithFailedLastAttempt()
    {
        var db = CreateDb();
        db.Orders.Find(101)!.RetryNumber = 2;
        db.Orders.Find(101)!.RetryOfOrderId = 102;
        db.Orders.Find(102)!.RetryNumber = 1;
        db.SaveChanges();
        await ServicesFor(db, AsCourier(Oleh)).Stops.MarkFailed(OlehStop1, new CourierFailDto { Reason = "NoAccess", Comment = "код не підходить" }, None).Ok();
        return (db, new OrderService(db, new FakeCurrentUser { UserId = 2, BusinessId = TestData.BusinessA }));
    }

    [Fact]
    public async Task Attention_ShowsWholeHistoryOfAttempts()
    {
        var (_, orders) = await WithFailedLastAttempt();

        var order = Assert.Single(await orders.GetAttention(None));

        Assert.Equal((101, 3), (order.Id, order.AttemptsCount));
        Assert.Equal([102, 101], order.Attempts.Select(a => a.OrderId));
        Assert.Equal(("немає доступу", "код не підходить"), (order.Attempts[1].Reason, order.Attempts[1].Details));
        Assert.NotNull(order.Attempts[1].CourierName);
    }

    [Fact]
    public async Task Retry_ByDispatcher_TakesNewWindowAndKeepsNote()
    {
        var (db, orders) = await WithFailedLastAttempt();
        var addressId = db.Orders.Find(101)!.CustomerAddressId;
        await orders.SaveNote(101, new OrderNoteDto { Note = " після 12:00 " }, None);

        var created = await orders.Retry(101, new OrderRetryDto
        {
            DeliveryDate = KyivClock.Today.AddDays(1), CustomerAddressId = addressId,
            WindowFrom = new TimeOnly(12, 0), WindowTo = new TimeOnly(15, 0),
        }, None).Ok();

        var retry = db.Orders.Find(created.Id)!;
        Assert.Equal((new TimeOnly(12, 0), new TimeOnly(15, 0), "після 12:00", 3),
            (retry.WindowFrom!.Value, retry.WindowTo!.Value, retry.DispatcherNote, retry.RetryNumber));
        Assert.Empty(await orders.GetAttention(None));   // рішення прийнято — картка зникає
    }

    [Fact]
    public void RetryComment_DoesNotAccumulateMarks_KeepsCustomerComment()
    {
        var first = RetryRules.Comment(1, 10, "немає вдома", "Дзвонити заздалегідь");
        var second = RetryRules.Comment(2, 11, "немає доступу", first);

        Assert.Equal("Повторна спроба 1 з 2 — №10: немає вдома | Дзвонити заздалегідь", first);
        Assert.Equal("Повторна спроба 2 з 2 — №11: немає доступу | Дзвонити заздалегідь", second);
        Assert.False(RetryRules.CanRetry(2));
    }

    [Fact]
    public void Planning_RetryStopsGoFirst()
    {
        var normal = new PlanningStop(1, [Order(1, isRetry: false, from: new TimeOnly(9, 0), to: new TimeOnly(10, 0))]);
        var retry = new PlanningStop(2, [Order(2, isRetry: true)]);
        var matrix = StraightLineDistances.Build([new GeoPoint(50.45, 30.6), normal.Location, retry.Location]);

        var sorted = CourierAssigner.SortByPriority([normal, retry], new PlanningSettings(4, 10), matrix);

        Assert.Equal([retry, normal], sorted);
    }

    // ---------- Регулярні замовлення ----------

    [Theory]
    [InlineData("Weekly", null, "", 7, true)]          // через тиждень — той самий день тижня
    [InlineData("Weekly", null, "", 3, false)]
    [InlineData("EveryNDays", 3, "", 6, true)]
    [InlineData("EveryNDays", 3, "", 4, false)]
    [InlineData("WeekDays", null, "1,3,5", 2, true)]   // 2026-12-14 — понеділок; +2 дні = середа
    [InlineData("WeekDays", null, "1,3,5", 1, false)]  // вівторок
    [InlineData("Weekly", null, "", -7, false)]        // до дати початку — ні
    public void Recurrence_IsDue(string frequency, int? interval, string weekDays, int daysFromStart, bool expected)
    {
        var start = new DateOnly(2026, 12, 14);   // понеділок
        Assert.Equal(expected, RecurrenceRules.IsDue(frequency, start, interval, RecurrenceRules.ParseWeekDays(weekDays), start.AddDays(daysFromStart)));
    }

    [Fact]
    public async Task Generator_CreatesOrderOnce_NoDuplicatesOnRepeat()
    {
        var db = TestData.CreateDb();
        var today = KyivClock.Today;
        db.RecurringOrders.Add(Template(1, today, isActive: true));
        db.SaveChanges();
        var generator = new RecurringOrderGenerator(db);

        var first = await generator.Generate(today, businessId: null, userId: null, None);
        var second = await generator.Generate(today, businessId: null, userId: null, None);

        Assert.Equal((1, 0), (first.Created, first.AlreadyExisted));
        Assert.Equal((0, 1), (second.Created, second.AlreadyExisted));
        var order = Assert.Single(db.Orders.Where(o => o.RecurringOrderId == 1));
        Assert.Equal(("Recurring", today, new TimeOnly(10, 0)), (order.Source, order.DeliveryDate, order.WindowFrom!.Value));
        Assert.Equal(120m, db.OrderItems.Single(i => i.OrderId == order.Id).UnitPrice);   // ціна — поточна з довідника
        Assert.Equal(today, db.RecurringOrders.Find(1)!.LastGeneratedDate);
    }

    [Fact]
    public async Task Generator_SkipsPausedAndNotDueTemplates()
    {
        var db = TestData.CreateDb();
        var today = KyivClock.Today;
        db.RecurringOrders.AddRange(Template(1, today, isActive: false), Template(2, today.AddDays(-1), isActive: true));
        db.SaveChanges();

        var result = await new RecurringOrderGenerator(db).Generate(today, null, null, None);

        Assert.Equal(0, result.Created);
        Assert.Empty(db.Orders.Where(o => o.RecurringOrderId != null));
    }

    // Сервер був вимкнений і о 18:00, і о 06:00: після запуску з'являються замовлення на завтра, а повторний запуск нічого не дублює.
    [Fact]
    public async Task Generator_CatchUp_CreatesForTomorrow_WithoutDuplicates()
    {
        var db = TestData.CreateDb();
        db.RecurringOrders.Add(Template(1, KyivClock.Today.AddDays(1), isActive: true));
        db.SaveChanges();
        var generator = new RecurringOrderGenerator(db);

        await generator.GenerateTodayAndTomorrow(businessId: null, userId: null, None);
        await generator.GenerateTodayAndTomorrow(businessId: null, userId: null, None);

        Assert.Equal(KyivClock.Today.AddDays(1), Assert.Single(db.Orders.Where(o => o.RecurringOrderId == 1)).DeliveryDate);
    }

    // Вікно шаблону — 10:00–12:00: о 11:00 ще встигаємо, о 12:00 — вже ні.
    [Theory]
    [InlineData(11, 1)]
    [InlineData(12, 0)]
    public async Task Generator_SkipsDeliveriesWhoseTimeHasPassed(int hour, int expected)
    {
        var db = TestData.CreateDb();
        db.RecurringOrders.Add(Template(1, KyivClock.Today, isActive: true));
        db.SaveChanges();

        var result = await new RecurringOrderGenerator(db).Generate(KyivClock.Today, null, null, None, notBefore: new TimeOnly(hour, 0));

        Assert.Equal(expected, result.Created);
    }

    [Fact]
    public async Task NewTemplate_CreatesTomorrowOrderImmediately()
    {
        var db = TestData.CreateDb();
        var service = new RecurringOrderService(db, new FakeCurrentUser { BusinessId = TestData.BusinessA }, new RecurringOrderGenerator(db));
        var tomorrow = KyivClock.Today.AddDays(1);

        var saved = await service.Create(new RecurringOrderSaveDto
        {
            CustomerAddressId = TestData.CustomerAddressA, Frequency = "Weekly", StartDate = tomorrow,
            Items = [new OrderItemSaveDto { ProductId = TestData.ProductWaterA, Quantity = 1 }],
        }, None).Ok();

        Assert.Equal([tomorrow], saved.CreatedDates);
        var hint = await service.GetTomorrow(None);
        Assert.Equal((1, 0), (hint.Created, hint.Pending));
    }

    // ---------- Сповіщення ----------

    [Fact]
    public async Task Delivered_NotifiesNextCustomer_IfLinkedToBot()
    {
        var db = CreateDb();
        db.Customers.Find(TestData.CustomerA)!.TelegramChatId = 12345;
        db.SaveChanges();
        var sender = new FakeNotificationSender();

        await ServicesFor(db, AsCourier(Oleh), sender).Stops.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();

        var (_, text) = Assert.Single(sender.Sent);
        Assert.Contains("буде у вас приблизно через ~20 хв", text);   // 9:30 + 10 хв обслуговування → 10:00
        Assert.NotNull(db.RouteStops.Find(OlehStop2)!.NotifiedAt);
        Assert.Contains(db.OrderStatusHistories, h => h.OrderId == 102 && h.OrderStatusId == 2 && h.Reason != null && h.Reason.StartsWith("сповіщено: Telegram — "));
    }

    [Fact]
    public async Task Delivered_CustomerNotLinked_NothingSent()
    {
        var db = CreateDb();
        var sender = new FakeNotificationSender();

        await ServicesFor(db, AsCourier(Oleh), sender).Stops.MarkDelivered(OlehStop1, new CourierStopActionDto(), None).Ok();

        Assert.Empty(sender.Sent);
        Assert.Null(db.RouteStops.Find(OlehStop2)!.NotifiedAt);
    }

    [Fact]
    public void DeliveryWindow_RoundsTo15Minutes_InsideCustomerWindow()
    {
        Assert.Equal((new TimeOnly(14, 0), new TimeOnly(15, 0)), NotificationTexts.DeliveryWindow(new TimeOnly(14, 30), null, null));
        Assert.Equal((new TimeOnly(14, 0), new TimeOnly(14, 45)),
            NotificationTexts.DeliveryWindow(new TimeOnly(14, 30), new TimeOnly(13, 0), new TimeOnly(14, 45)));
    }

    private static RecurringOrder Template(int id, DateOnly start, bool isActive) => new()
    {
        Id = id, BusinessId = TestData.BusinessA, CustomerAddressId = TestData.CustomerAddressA, Frequency = "Weekly",
        StartDate = start, WindowFrom = new TimeOnly(10, 0), WindowTo = new TimeOnly(12, 0), IsActive = isActive,
        RecurringOrderItems = [new RecurringOrderItem { ProductId = TestData.ProductWaterA, Quantity = 2 }],
    };

    private static PlanningOrder Order(int id, bool isRetry, TimeOnly? from = null, TimeOnly? to = null) =>
        new(id, id, $"адреса {id}", new GeoPoint(50.45 + id * 0.01, 30.52), "Right", 1, true, 20, 1, from, to, [], null, isRetry);
}
