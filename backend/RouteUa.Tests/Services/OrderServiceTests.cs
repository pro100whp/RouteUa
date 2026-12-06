using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Services;
using RouteUa.Domain.Entities;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.Services;

// Замовлення: ізоляція бізнесів, створення з позиціями, ціни, скасування через історію статусів.
public class OrderServiceTests
{
    private readonly TestDbContext _db = TestData.CreateDb();

    private OrderService ServiceFor(int businessId) =>
        new(_db, new FakeCurrentUser { UserId = 1, BusinessId = businessId });

    private static OrderSaveDto Save(int customerAddressId, params (int ProductId, int Quantity)[] items) => new()
    {
        CustomerAddressId = customerAddressId,
        DeliveryDate = KyivClock.Today.AddDays(1),
        Items = items.Select(i => new OrderItemSaveDto { ProductId = i.ProductId, Quantity = i.Quantity }).ToList(),
    };

    [Fact]
    public async Task GetOrder_OfAnotherBusiness_IsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ServiceFor(TestData.BusinessA).GetOrder(TestData.OrderB, CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_WithForeignCustomerAddress_IsRejected()
    {
        var dto = Save(TestData.CustomerAddressB, (TestData.ProductWaterA, 1));

        await Assert.ThrowsAsync<BadRequestException>(() => ServiceFor(TestData.BusinessA).CreateOrder(dto, CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_WithForeignProduct_IsRejected()
    {
        var dto = Save(TestData.CustomerAddressA, (TestData.ProductWaterB, 1));

        await Assert.ThrowsAsync<BadRequestException>(() => ServiceFor(TestData.BusinessA).CreateOrder(dto, CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_CopiesCurrentPrice_AndAddsStatusNew()
    {
        var order = await ServiceFor(TestData.BusinessA).CreateOrder(Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 3)), CancellationToken.None);

        Assert.Equal("New", order.StatusCode);
        Assert.Equal(120, order.Items.Single().UnitPrice);
        Assert.Single(_db.OrderStatusHistories.Where(h => h.OrderId == order.Id));
    }

    [Fact]
    public async Task UpdateOrder_KeepsOldPriceOfExistingItem()
    {
        var order = await ServiceFor(TestData.BusinessA).UpdateOrder(TestData.OrderA, Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 5)), CancellationToken.None);

        var item = order.Items.Single();
        Assert.Equal(5, item.Quantity);
        Assert.Equal(100, item.UnitPrice); // ціна на момент замовлення, а не поточна 120
    }

    [Fact]
    public async Task CancelOrder_AddsHistoryRecord_InsteadOfDeleting()
    {
        var service = ServiceFor(TestData.BusinessA);

        var order = await service.CancelOrder(TestData.OrderA, new OrderCancelDto { Reason = "Клієнт передумав" }, CancellationToken.None);
        var history = await service.GetHistory(TestData.OrderA, CancellationToken.None);

        Assert.Equal("Cancelled", order.StatusCode);
        Assert.False(order.CanEdit);
        Assert.Equal(["New", "Cancelled"], history.Select(h => h.StatusCode));
        Assert.Contains(_db.Orders, o => o.Id == TestData.OrderA); // замовлення лишилось у БД
    }

    [Fact]
    public async Task CancelledOrder_CannotBeEditedOrCancelledAgain()
    {
        var service = ServiceFor(TestData.BusinessA);
        await service.CancelOrder(TestData.OrderA, new OrderCancelDto(), CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(() => service.CancelOrder(TestData.OrderA, new OrderCancelDto(), CancellationToken.None));
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateOrder(TestData.OrderA, Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 1)), CancellationToken.None));
    }

    [Fact]
    public async Task OrderInDelivery_CannotBeEdited()
    {
        _db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = TestData.OrderA, OrderStatusId = 3, ChangedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            ServiceFor(TestData.BusinessA).UpdateOrder(TestData.OrderA, Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 1)), CancellationToken.None));
        Assert.Contains("В дорозі", error.Message);
    }

    [Fact]
    public async Task CreateOrder_InThePast_IsRejected()
    {
        var dto = Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 1));
        dto.DeliveryDate = KyivClock.Today.AddDays(-1);

        await Assert.ThrowsAsync<BadRequestException>(() => ServiceFor(TestData.BusinessA).CreateOrder(dto, CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_DuplicateProductLines_IsRejected()
    {
        var dto = Save(TestData.CustomerAddressA, (TestData.ProductWaterA, 1), (TestData.ProductWaterA, 2));

        await Assert.ThrowsAsync<BadRequestException>(() => ServiceFor(TestData.BusinessA).CreateOrder(dto, CancellationToken.None));
    }

    [Fact]
    public async Task PlatformAdminWithoutBusiness_IsForbidden()
    {
        var service = new OrderService(_db, new FakeCurrentUser { BusinessId = null });

        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetOrder(TestData.OrderA, CancellationToken.None));
    }
}
