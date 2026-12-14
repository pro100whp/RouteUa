using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;
using RouteUa.Application.Services.Orders;

namespace RouteUa.Application.Services;

// Замовлення: список (з уявлення vw_OrderDetails), створення, редагування, скасування, історія статусів.
// Статус зберігається ЛИШЕ в історії (OrderStatusHistory): поточний = останній запис. Прямого поля статусу немає.
// Замовлення не видаляються — їх скасовують (новий запис історії «Скасоване»).
public class OrderService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public OrderService(IAppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<OrderListItemDto>> GetOrders(OrderFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var date = filter.Date ?? KyivClock.Today;
        var query = _db.VwOrderDetails.Where(o => o.BusinessId == businessId && (filter.AllDates || o.DeliveryDate == date));

        if (!string.IsNullOrWhiteSpace(filter.Status)) query = query.Where(o => o.StatusCode == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.Bank)) query = query.Where(o => o.RiverBank == filter.Bank);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = filter.Search.Trim();
            query = query.Where(o => o.CustomerName.Contains(text) || o.CustomerPhone.Contains(text)
                                     || o.Street.Contains(text) || o.OrderId.ToString() == text);
        }

        if (filter.AllDates)
            return (await query.OrderByDescending(o => o.DeliveryDate).ThenByDescending(o => o.OrderId).Take(10).ToListAsync(cancellationToken))
                .Select(o => o.ToDto()).ToList();

        var rows = await query.OrderBy(o => o.RiverBank).ThenBy(o => o.Street).ThenBy(o => o.House)
            .ToListAsync(cancellationToken);
        return rows.Select(o => o.ToDto()).ToList();
    }

    public async Task<OrderDto> GetOrder(int id, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        var status = await GetCurrentStatus(order.Id, cancellationToken);
        return ToDto(order, status);
    }

    public async Task<Result<OrderDto>> CreateOrder(OrderSaveDto dto, CancellationToken cancellationToken)
    {
        if (dto.DeliveryDate < KyivClock.Today) return DateInPast;

        var customerAddress = await FindCustomerAddress(dto.CustomerAddressId, cancellationToken);
        if (customerAddress == null) return AddressNotFound;
        var lines = dto.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
        var added = await AddOrder(customerAddress, dto.DeliveryDate!.Value, dto.WindowFrom, dto.WindowTo, dto.Comment, lines, "Manual", cancellationToken);
        if (added.Value is not { } order) return added.Refusal!;
        await _db.SaveChangesAsync(cancellationToken);
        return await GetOrder(order.Id, cancellationToken);
    }

    public async Task<Result<OrderDto>> UpdateOrder(int id, OrderSaveDto dto, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        var status = await GetCurrentStatus(order.Id, cancellationToken);
        if (!OrderStatusCodes.CanEdit(status.Code))
            return Refusal.Conflict($"Замовлення у статусі «{status.Name}» змінювати не можна.");

        var customerAddress = await FindCustomerAddress(dto.CustomerAddressId, cancellationToken);
        if (customerAddress == null) return AddressNotFound;
        if (SetWindow(order, dto.WindowFrom, dto.WindowTo) is { } wrongWindow) return wrongWindow;
        if (await ReplaceItems(order, dto.Items.Select(i => (i.ProductId, i.Quantity)).ToList(), cancellationToken) is { } wrongItems) return wrongItems;
        order.CustomerAddress = customerAddress;
        order.DeliveryDate = dto.DeliveryDate!.Value;
        order.Comment = EmptyToNull(dto.Comment);

        await _db.SaveChangesAsync(cancellationToken);
        return await GetOrder(order.Id, cancellationToken);
    }

    // Скасування = новий запис в історії статусів (замовлення лишається в БД для звітів).
    public async Task<Result<OrderDto>> CancelOrder(int id, OrderCancelDto dto, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        var status = await GetCurrentStatus(order.Id, cancellationToken);
        if (status.IsFinal)
            return Refusal.Conflict($"Замовлення вже у кінцевому статусі «{status.Name}».");

        await AddStatus(order, OrderStatusCodes.Cancelled, EmptyToNull(dto.Reason), cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetOrder(order.Id, cancellationToken);
    }

    public async Task<List<OrderStatusHistoryDto>> GetHistory(int id, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        var rows = await _db.OrderStatusHistories
            .Where(h => h.OrderId == order.Id)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new { h.OrderStatus.Code, h.OrderStatus.Name, h.ChangedAt, ChangedBy = h.ChangedByUser != null ? h.ChangedByUser.FullName : null, h.Reason })
            .ToListAsync(cancellationToken);
        // У БД час зберігається в UTC (SYSUTCDATETIME) — позначаємо це, щоб браузер показав київський час.
        return rows.Select(h => new OrderStatusHistoryDto(h.Code, h.Name, DateTime.SpecifyKind(h.ChangedAt, DateTimeKind.Utc), h.ChangedBy, h.Reason)).ToList();
    }

    // Скільки днів назад шукати невдалі доставки без рішення.
    private const int AttentionDays = 30;

    // «Потребує уваги диспетчера»: «Не вдалося» на останній (другій) повторній спробі, і нової спроби ще немає.
    // Рішення диспетчера — «Запланувати ще раз» або «Скасувати».
    public async Task<List<AttentionOrderDto>> GetAttention(CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var since = KyivClock.Today.AddDays(-AttentionDays);
        var orders = await _db.Orders.AsNoTracking()
            .Include(o => o.CustomerAddress.Customer).Include(o => o.CustomerAddress.Address)
            .Where(o => o.BusinessId == businessId && o.DeliveryDate >= since && o.RetryNumber >= RetryRules.MaxRetries
                        && !_db.Orders.Any(r => r.RetryOfOrderId == o.Id))
            .OrderBy(o => o.DeliveryDate).ThenBy(o => o.Id)
            .ToListAsync(cancellationToken);
        var statuses = await CurrentOrderStatuses.Load(_db, orders.Select(o => o.Id).ToList(), cancellationToken);
        orders = orders.Where(o => statuses.GetValueOrDefault(o.Id)?.Code == OrderStatusCodes.Failed).ToList();
        var attempts = await LoadAttempts(orders.Select(o => o.Id).ToList(), cancellationToken);

        return orders.Select(o =>
        {
            var (place, customer, address) = (o.CustomerAddress, o.CustomerAddress.Customer, o.CustomerAddress.Address);
            return new AttentionOrderDto(o.Id, o.DeliveryDate, customer.Id, customer.FullName, customer.Phone, place.Id,
                $"{address.Street}, {address.House}" + (place.Apartment != null ? $", кв. {place.Apartment}" : ""),
                o.WindowFrom, o.WindowTo, o.DispatcherNote, o.RetryNumber + 1, attempts[o.Id]);
        }).ToList();
    }

    // Історія спроб: від останнього замовлення йдемо назад по RetryOfOrderId (кожна спроба — окреме замовлення).
    private async Task<Dictionary<int, List<DeliveryAttemptDto>>> LoadAttempts(List<int> lastOrderIds, CancellationToken cancellationToken)
    {
        var chains = new Dictionary<int, Order>();
        var next = lastOrderIds;
        while (next.Count > 0)
        {
            var loaded = await _db.Orders.AsNoTracking().Where(o => next.Contains(o.Id)).ToListAsync(cancellationToken);
            loaded.ForEach(o => chains[o.Id] = o);
            next = loaded.Where(o => o.RetryOfOrderId.HasValue && !chains.ContainsKey(o.RetryOfOrderId.Value))
                .Select(o => o.RetryOfOrderId!.Value).ToList();
        }

        var ids = chains.Keys.ToList();
        var reasons = (await _db.OrderStatusHistories
                .Where(h => ids.Contains(h.OrderId) && h.OrderStatus.Code == OrderStatusCodes.Failed)
                .Select(h => new { h.OrderId, h.Id, h.Reason })
                .ToListAsync(cancellationToken))
            .GroupBy(h => h.OrderId)
            .ToDictionary(g => g.Key, g => g.MaxBy(h => h.Id)!.Reason);
        var couriers = (await _db.RouteStops
                .Where(s => ids.Contains(s.OrderId))
                .Select(s => new { s.OrderId, s.Id, s.Route.Courier.FullName })
                .ToListAsync(cancellationToken))
            .GroupBy(s => s.OrderId)
            .ToDictionary(g => g.Key, g => g.MaxBy(s => s.Id)!.FullName);

        return lastOrderIds.ToDictionary(id => id, id =>
        {
            var attempts = new List<DeliveryAttemptDto>();
            for (var order = chains[id]; order != null; order = order.RetryOfOrderId is { } previous ? chains.GetValueOrDefault(previous) : null)
            {
                var reason = StopFailReasons.Parse(reasons.GetValueOrDefault(order.Id));
                attempts.Insert(0, new DeliveryAttemptDto(order.RetryNumber + 1, order.Id, order.DeliveryDate,
                    couriers.GetValueOrDefault(order.Id), reason.Text, reason.Details));
            }
            return attempts;
        });
    }

    // Нотатка диспетчера («домовились на суботу після 12:00»). Статус замовлення не змінює.
    public async Task SaveNote(int id, OrderNoteDto dto, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        order.DispatcherNote = EmptyToNull(dto.Note);
        await _db.SaveChangesAsync(cancellationToken);
    }

    // «Запланувати ще раз»: диспетчер вирішив спробувати ще (поза лімітом автоматичних спроб).
    public async Task<Result<OrderDto>> Retry(int id, OrderRetryDto dto, CancellationToken cancellationToken)
    {
        var order = await FindOrder(id, cancellationToken);
        var status = await GetCurrentStatus(order.Id, cancellationToken);
        if (status.Code != OrderStatusCodes.Failed)
            return Refusal.Conflict("Ще раз можна запланувати лише замовлення зі статусом «Не вдалося».");
        if (dto.DeliveryDate!.Value < KyivClock.Today) return DateInPast;

        var retry = await new OrderRetryService(_db).CreateRetry(order.Id, dto.DeliveryDate.Value, "рішення диспетчера",
                        _currentUser.UserId, ignoreLimit: true, cancellationToken);
        if (retry == null) return Refusal.Conflict("Для цього замовлення вже створено повторну спробу.");
        if (dto.CustomerAddressId is { } addressId)   // диспетчер змінив адресу або вікно
        {
            var customerAddress = await FindCustomerAddress(addressId, cancellationToken);
            if (customerAddress == null) return AddressNotFound;
            if (SetWindow(retry, dto.WindowFrom, dto.WindowTo) is { } wrongWindow) return wrongWindow;
            retry.CustomerAddressId = customerAddress.Id;
        }
        await _db.SaveChangesAsync(cancellationToken);
        return await GetOrder(retry.Id, cancellationToken);
    }

    private static readonly Refusal DateInPast = Refusal.BadRequest("Дата доставки не може бути в минулому.");
    private static readonly Refusal AddressNotFound = Refusal.BadRequest("Адресу клієнта не знайдено.");

    // Створює замовлення з позиціями і статусом «Нове» в контексті БД (без збереження).
    // Використовується і формою, і імпортом з файлу.
    public async Task<Result<Order>> AddOrder(CustomerAddress customerAddress, DateOnly deliveryDate, TimeOnly? windowFrom, TimeOnly? windowTo,
        string? comment, List<(int ProductId, int Quantity)> lines, string source, CancellationToken cancellationToken)
    {
        var order = new Order
        {
            BusinessId = _currentUser.GetBusinessId(),
            CustomerAddress = customerAddress,
            DeliveryDate = deliveryDate,
            Comment = EmptyToNull(comment),
            Source = source,
            TrackingToken = RandomCodes.TrackingToken(),
        };
        if (SetWindow(order, windowFrom, windowTo) is { } wrongWindow) return wrongWindow;
        if (await ReplaceItems(order, lines, cancellationToken) is { } wrongItems) return wrongItems;
        _db.Orders.Add(order);
        await AddStatus(order, OrderStatusCodes.New, null, cancellationToken);
        return order;
    }

    // Приводить позиції замовлення до списку lines: прибрані товари видаляє, наявним змінює кількість, нові додає.
    // Наявні позиції зберігають стару ціну (ціна фіксується на момент замовлення); нові — беруть поточну з довідника.
    private async Task<Refusal?> ReplaceItems(Order order, List<(int ProductId, int Quantity)> lines, CancellationToken cancellationToken)
    {
        if (ValidateLines(lines) is { } wrongLines) return wrongLines;
        var products = await LoadProducts(lines.Select(l => l.ProductId), cancellationToken);
        if (products.Count != lines.Count) return Refusal.BadRequest("Деякі товари не знайдено. Оновіть сторінку.");
        var existingItems = order.OrderItems.ToDictionary(i => i.ProductId);
        var disabled = products.Values.FirstOrDefault(p => !p.IsActive && !existingItems.ContainsKey(p.Id));
        if (disabled != null) return Refusal.BadRequest($"Товар «{disabled.Name}» вимкнено — його не можна додати в замовлення.");

        foreach (var removed in existingItems.Values.Where(i => lines.All(l => l.ProductId != i.ProductId)))
        {
            order.OrderItems.Remove(removed);
            _db.OrderItems.Remove(removed);
        }

        foreach (var (productId, quantity) in lines)
        {
            if (existingItems.TryGetValue(productId, out var existing))
            {
                existing.Quantity = quantity;
                continue;
            }
            var product = products[productId];
            order.OrderItems.Add(new OrderItem { Product = product, Quantity = quantity, UnitPrice = product.Price });
        }
        return null;
    }

    private static Refusal? ValidateLines(List<(int ProductId, int Quantity)> lines)
    {
        if (lines.Count == 0) return Refusal.BadRequest("Додайте хоча б один товар.");
        if (lines.Any(l => l.Quantity <= 0)) return Refusal.BadRequest("Кількість товару має бути більшою за 0.");
        if (lines.Select(l => l.ProductId).Distinct().Count() != lines.Count)
            return Refusal.BadRequest("Один товар указано двічі — об'єднайте рядки.");
        return null;
    }

    // Товари бізнесу за id (чужих товарів у результаті не буде).
    private async Task<Dictionary<int, Product>> LoadProducts(IEnumerable<int> productIds, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var ids = productIds.Distinct().ToList();
        return await _db.Products.Where(p => p.BusinessId == businessId && ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
    }

    private static Refusal? SetWindow(Order order, TimeOnly? from, TimeOnly? to)
    {
        if (from.HasValue && to.HasValue && from >= to)
            return Refusal.BadRequest("Початок вікна доставки має бути раніше за кінець.");
        order.WindowFrom = from;
        order.WindowTo = to;
        return null;
    }

    private async Task AddStatus(Order order, string statusCode, string? reason, CancellationToken cancellationToken)
    {
        var statusId = await _db.OrderStatuses.Where(s => s.Code == statusCode).Select(s => s.Id).FirstAsync(cancellationToken);
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            Order = order,
            OrderStatusId = statusId,
            ChangedAt = DateTime.UtcNow,
            ChangedByUserId = _currentUser.UserId,
            Reason = reason,
        });
    }

    // Поточний статус = останній запис історії.
    private async Task<OrderStatus> GetCurrentStatus(int orderId, CancellationToken cancellationToken)
    {
        return await _db.OrderStatusHistories
                   .Where(h => h.OrderId == orderId)
                   .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
                   .Select(h => h.OrderStatus)
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new InvalidOperationException($"У замовлення №{orderId} немає історії статусів.");
    }

    private async Task<Order> FindOrder(int id, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        return await _db.Orders
                   .Include(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
                   .Include(o => o.CustomerAddress).ThenInclude(ca => ca.Customer)
                   .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                   .FirstOrDefaultAsync(o => o.Id == id && o.BusinessId == businessId, cancellationToken)
               ?? throw new NotFoundException("Замовлення не знайдено.");
    }

    // Адреса клієнта лише свого бізнесу (через клієнта).
    private async Task<CustomerAddress?> FindCustomerAddress(int customerAddressId, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        return await _db.CustomerAddresses
                   .Include(ca => ca.Address).Include(ca => ca.Customer)
                   .FirstOrDefaultAsync(ca => ca.Id == customerAddressId && ca.Customer.BusinessId == businessId, cancellationToken);
    }

    private static OrderDto ToDto(Order order, OrderStatus status) => new(
        order.Id, order.CustomerAddress.CustomerId, order.CustomerAddress.Customer.FullName, order.CustomerAddressId,
        DtoMappings.FormatAddress(order.CustomerAddress), order.DeliveryDate, order.WindowFrom, order.WindowTo,
        order.Comment, order.Source, status.Code, status.Name, OrderStatusCodes.CanEdit(status.Code),
        order.OrderItems.Select(i => new OrderItemDto(i.ProductId, i.Product.Name, i.Quantity, i.UnitPrice, i.Product.UnitWeightKg)).ToList(),
        order.TrackingToken, order.RetryNumber);

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
