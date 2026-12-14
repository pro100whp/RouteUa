using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.RecurringOrders;

// Регулярні замовлення (шаблони) бізнесу: список, створення, редагування, пауза, видалення.
// Самі замовлення з них створює RecurringOrderGenerator.
public class RecurringOrderService(IAppDbContext db, ICurrentUser currentUser, RecurringOrderGenerator generator)
{
    public async Task<List<RecurringOrderDto>> GetAll(CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var templates = await Query().Where(r => r.BusinessId == businessId)
            .OrderByDescending(r => r.IsActive).ThenBy(r => r.CustomerAddress.Customer.FullName)
            .ToListAsync(cancellationToken);
        var counts = await db.Orders.Where(o => o.BusinessId == businessId && o.RecurringOrderId != null)
            .GroupBy(o => o.RecurringOrderId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);
        return templates.Select(t => ToDto(t, counts.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task<Result<RecurringSavedDto>> Create(RecurringOrderSaveDto dto, CancellationToken cancellationToken)
    {
        var template = new RecurringOrder { BusinessId = currentUser.GetBusinessId(), CreatedAt = DateTime.UtcNow };
        if (await Apply(template, dto, cancellationToken) is { } refusal) return refusal;
        db.RecurringOrders.Add(template);
        await db.SaveChangesAsync(cancellationToken);
        return await GenerateNow(template.Id, cancellationToken);
    }

    public async Task<Result<RecurringSavedDto>> Update(int id, RecurringOrderSaveDto dto, CancellationToken cancellationToken)
    {
        var template = await Find(id, cancellationToken);
        if (await Apply(template, dto, cancellationToken) is { } refusal) return refusal;
        await db.SaveChangesAsync(cancellationToken);
        return await GenerateNow(id, cancellationToken);
    }

    // Пауза / відновлення: на паузі замовлення не створюються, шаблон зберігається.
    public async Task<RecurringSavedDto> SetActive(int id, bool isActive, CancellationToken cancellationToken)
    {
        var template = await Find(id, cancellationToken);
        template.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        return await GenerateNow(id, cancellationToken);
    }

    // Новий, змінений або знятий з паузи шаблон не чекає 18:00: замовлення на сьогодні (якщо ще встигаємо) і завтра — одразу.
    private async Task<RecurringSavedDto> GenerateNow(int id, CancellationToken cancellationToken)
    {
        var results = await generator.GenerateTodayAndTomorrow(currentUser.GetBusinessId(), currentUser.UserId, cancellationToken, id);
        return new RecurringSavedDto(await Get(id, cancellationToken),
            results.Where(r => r.Created > 0).Select(r => r.Date).ToList(), results.Where(r => r.AlreadyExisted > 0).Select(r => r.Date).ToList());
    }

    // Що з регулярними замовленнями на завтра: вже створено чи ще чекають 18:00.
    public async Task<RecurringTomorrowDto> GetTomorrow(CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var date = KyivClock.Today.AddDays(1);
        var orders = await db.Orders.Where(o => o.BusinessId == businessId && o.RecurringOrderId != null && o.DeliveryDate == date)
            .Select(o => new { o.RecurringOrderId, o.CreatedAt }).ToListAsync(cancellationToken);
        var templates = await db.RecurringOrders.Where(r => r.BusinessId == businessId && r.IsActive).ToListAsync(cancellationToken);
        var pending = templates.Count(t => orders.All(o => o.RecurringOrderId != t.Id)
                                           && RecurrenceRules.IsDue(t.Frequency, t.StartDate, t.IntervalDays, RecurrenceRules.ParseWeekDays(t.WeekDays), date));
        return new RecurringTomorrowDto(date, orders.Count,
            orders.Count == 0 ? null : DateTime.SpecifyKind(orders.Max(o => o.CreatedAt), DateTimeKind.Utc), pending);
    }

    // Видалити можна лише шаблон, з якого ще не створено жодного замовлення (інакше зв'язок з історією загубиться).
    public async Task<Refusal?> Delete(int id, CancellationToken cancellationToken)
    {
        var template = await Find(id, cancellationToken);
        if (await db.Orders.AnyAsync(o => o.RecurringOrderId == id, cancellationToken))
            return Refusal.Conflict("З цього шаблону вже створено замовлення — поставте його на паузу замість видалення.");
        db.RecurringOrderItems.RemoveRange(template.RecurringOrderItems);
        db.RecurringOrders.Remove(template);
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    // «Згенерувати вручну» — те саме, що робить фоновий сервіс, але для свого бізнесу і на будь-яку дату.
    public async Task<Result<RecurringGenerateResultDto>> Generate(DateOnly date, CancellationToken cancellationToken)
    {
        if (date < KyivClock.Today) return Refusal.BadRequest("Не можна створювати замовлення на минулу дату.");
        return await generator.Generate(date, currentUser.GetBusinessId(), currentUser.UserId, cancellationToken);
    }

    private async Task<RecurringOrderDto> Get(int id, CancellationToken cancellationToken)
    {
        var template = await Find(id, cancellationToken);
        var count = await db.Orders.CountAsync(o => o.RecurringOrderId == id, cancellationToken);
        return ToDto(template, count);
    }

    // Перевірка і перенесення полів форми в шаблон; рядки товарів приводимо до списку з форми.
    private async Task<Refusal?> Apply(RecurringOrder template, RecurringOrderSaveDto dto, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        if (!RecurrenceFrequencies.All.Contains(dto.Frequency))
            return Refusal.BadRequest("Періодичність: щотижня, кожні N днів або дні тижня.");
        if (dto.Frequency == RecurrenceFrequencies.EveryNDays && dto.IntervalDays is not > 0)
            return Refusal.BadRequest("Вкажіть, кожні скільки днів возити.");
        var weekDays = dto.WeekDays.Where(d => d is >= 1 and <= 7).Distinct().Order().ToList();
        if (dto.Frequency == RecurrenceFrequencies.WeekDays && weekDays.Count == 0)
            return Refusal.BadRequest("Виберіть хоча б один день тижня.");
        if (dto.WindowFrom.HasValue && dto.WindowTo.HasValue && dto.WindowFrom >= dto.WindowTo)
            return Refusal.BadRequest("Початок вікна доставки має бути раніше за кінець.");
        if (dto.Items.Count == 0 || dto.Items.Any(i => i.Quantity <= 0))
            return Refusal.BadRequest("Додайте товари з кількістю більше 0.");
        if (dto.Items.Select(i => i.ProductId).Distinct().Count() != dto.Items.Count)
            return Refusal.BadRequest("Один товар указано двічі — об'єднайте рядки.");

        var address = await db.CustomerAddresses.Include(ca => ca.Customer)
            .FirstOrDefaultAsync(ca => ca.Id == dto.CustomerAddressId && ca.Customer.BusinessId == businessId, cancellationToken);
        if (address == null) return Refusal.BadRequest("Адресу клієнта не знайдено.");
        var productIds = dto.Items.Select(i => i.ProductId).ToList();
        var products = await db.Products.Where(p => p.BusinessId == businessId && productIds.Contains(p.Id)).ToListAsync(cancellationToken);
        if (products.Count != productIds.Count) return Refusal.BadRequest("Деякі товари не знайдено. Оновіть сторінку.");

        template.CustomerAddress = address;
        template.Frequency = dto.Frequency!;
        template.IntervalDays = dto.Frequency == RecurrenceFrequencies.EveryNDays ? dto.IntervalDays : null;
        template.WeekDays = dto.Frequency == RecurrenceFrequencies.WeekDays ? RecurrenceRules.FormatWeekDays(weekDays) : null;
        template.StartDate = dto.StartDate!.Value;
        template.WindowFrom = dto.WindowFrom;
        template.WindowTo = dto.WindowTo;
        template.Comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment.Trim();
        template.IsActive = dto.IsActive;

        foreach (var removed in template.RecurringOrderItems.Where(i => !productIds.Contains(i.ProductId)).ToList())
        {
            template.RecurringOrderItems.Remove(removed);
            db.RecurringOrderItems.Remove(removed);
        }
        foreach (var line in dto.Items)
        {
            var existing = template.RecurringOrderItems.FirstOrDefault(i => i.ProductId == line.ProductId);
            if (existing != null) existing.Quantity = line.Quantity;
            else template.RecurringOrderItems.Add(new RecurringOrderItem { ProductId = line.ProductId, Quantity = line.Quantity });
        }
        return null;
    }

    private IQueryable<RecurringOrder> Query() => db.RecurringOrders
        .Include(r => r.CustomerAddress).ThenInclude(ca => ca.Customer)
        .Include(r => r.CustomerAddress).ThenInclude(ca => ca.Address)
        .Include(r => r.RecurringOrderItems).ThenInclude(i => i.Product);

    private async Task<RecurringOrder> Find(int id, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        return await Query().FirstOrDefaultAsync(r => r.Id == id && r.BusinessId == businessId, cancellationToken)
               ?? throw new NotFoundException("Регулярне замовлення не знайдено.");
    }

    private static RecurringOrderDto ToDto(RecurringOrder t, int ordersCount)
    {
        var weekDays = RecurrenceRules.ParseWeekDays(t.WeekDays);
        var next = t.IsActive ? RecurrenceRules.NextDate(t.Frequency, t.StartDate, t.IntervalDays, weekDays, KyivClock.Today) : null;
        return new RecurringOrderDto(t.Id, t.CustomerAddress.CustomerId, t.CustomerAddress.Customer.FullName, t.CustomerAddressId,
            DtoMappings.FormatAddress(t.CustomerAddress), t.Frequency, t.IntervalDays, weekDays, t.StartDate,
            t.WindowFrom, t.WindowTo, t.Comment, t.IsActive, t.LastGeneratedDate, next,
            RecurrenceRules.Describe(t.Frequency, t.StartDate, t.IntervalDays, weekDays), ordersCount,
            t.RecurringOrderItems.OrderBy(i => i.Id).Select(i => new RecurringOrderItemDto(i.ProductId, i.Product.Name, i.Quantity)).ToList());
    }
}
