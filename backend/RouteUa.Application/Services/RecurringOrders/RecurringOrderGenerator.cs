using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.RecurringOrders;

// Без дублів (ще й унікальний індекс UX_Orders_Recurring_Date), тож запускати можна скільки завгодно разів.
public class RecurringOrderGenerator(IAppDbContext db)
{
    private static readonly TimeOnly DeliveryDayEnd = new(18, 0);

    // Фоновий сервіс, кнопка і збереження шаблону можуть збігтися в часі — по черзі, щоб не створити двічі.
    private static readonly SemaphoreSlim Lock = new(1, 1);

    public async Task<RecurringGenerateResultDto> Generate(DateOnly date, int? businessId, int? userId, CancellationToken cancellationToken,
        int? templateId = null, TimeOnly? notBefore = null)
    {
        await Lock.WaitAsync(cancellationToken);
        try
        {
            return await GenerateLocked(date, businessId, userId, templateId, notBefore, cancellationToken);
        }
        finally
        {
            Lock.Release();
        }
    }

    public async Task<List<RecurringGenerateResultDto>> GenerateTodayAndTomorrow(int? businessId, int? userId, CancellationToken cancellationToken, int? templateId = null) =>
    [
        await Generate(KyivClock.Today, businessId, userId, cancellationToken, templateId, TimeOnly.FromDateTime(KyivClock.Now)),
        await Generate(KyivClock.Today.AddDays(1), businessId, userId, cancellationToken, templateId),
    ];

    private async Task<RecurringGenerateResultDto> GenerateLocked(DateOnly date, int? businessId, int? userId, int? templateId, TimeOnly? notBefore,
        CancellationToken cancellationToken)
    {
        var templates = await db.RecurringOrders
            .Where(r => r.IsActive && r.StartDate <= date && (businessId == null || r.BusinessId == businessId) && (templateId == null || r.Id == templateId))
            .Include(r => r.RecurringOrderItems).ThenInclude(i => i.Product)
            .Include(r => r.CustomerAddress).ThenInclude(ca => ca.Customer)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);
        var existing = (await db.Orders
                .Where(o => o.RecurringOrderId != null && o.DeliveryDate == date)
                .Select(o => o.RecurringOrderId!.Value)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var statusNew = await db.OrderStatuses.Where(s => s.Code == OrderStatusCodes.New).Select(s => s.Id).FirstAsync(cancellationToken);

        var alreadyExisted = 0;
        var customers = new List<string>();
        foreach (var template in templates)
        {
            if (!RecurrenceRules.IsDue(template.Frequency, template.StartDate, template.IntervalDays,
                    RecurrenceRules.ParseWeekDays(template.WeekDays), date)) continue;
            if (existing.Contains(template.Id))
            {
                alreadyExisted++;
                continue;
            }

            if (notBefore is { } now && (template.WindowTo ?? DeliveryDayEnd) <= now) continue;

            var items = template.RecurringOrderItems.Where(i => i.Product.IsActive).ToList();
            if (items.Count == 0) continue;

            var order = new Order
            {
                BusinessId = template.BusinessId,
                CustomerAddressId = template.CustomerAddressId,
                DeliveryDate = date,
                WindowFrom = template.WindowFrom,
                WindowTo = template.WindowTo,
                Comment = template.Comment,
                Source = OrderSources.Recurring,
                TrackingToken = RandomCodes.TrackingToken(),
                RecurringOrderId = template.Id,
                CreatedAt = DateTime.UtcNow,
            };
            // Ціна — поточна з довідника (у шаблоні її немає: ціна може змінитися між доставками).
            foreach (var item in items)
                order.OrderItems.Add(new OrderItem { ProductId = item.ProductId, Quantity = item.Quantity, UnitPrice = item.Product.Price });
            db.Orders.Add(order);
            db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                Order = order,
                OrderStatusId = statusNew,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = userId,
                Reason = $"Створено з регулярного замовлення №{template.Id}",
            });
            if (template.LastGeneratedDate == null || template.LastGeneratedDate < date) template.LastGeneratedDate = date;
            existing.Add(template.Id);
            customers.Add(template.CustomerAddress.Customer.FullName);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new RecurringGenerateResultDto(date, customers.Count, alreadyExisted, customers);
    }
}
