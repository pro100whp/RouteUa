using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.RecurringOrders;

// Створює звичайні замовлення з регулярних (шаблонів) на дату: Source = Recurring, статус «Нове».
// Без дублів: якщо з шаблону на цю дату замовлення вже є — пропускаємо (у БД ще й унікальний індекс
// UX_Orders_Recurring_Date). Тому запускати можна скільки завгодно разів — і фоновому сервісу, і кнопці на сторінці.
public class RecurringOrderGenerator(IAppDbContext db)
{
    // businessId = null — для всіх бізнесів (фоновий сервіс уранці), інакше — лише для одного (кнопка на сторінці).
    public async Task<RecurringGenerateResultDto> Generate(DateOnly date, int? businessId, int? userId, CancellationToken cancellationToken)
    {
        var templates = await db.RecurringOrders
            .Where(r => r.IsActive && r.StartDate <= date && (businessId == null || r.BusinessId == businessId))
            .Include(r => r.RecurringOrderItems).ThenInclude(i => i.Product)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);
        var existing = (await db.Orders
                .Where(o => o.RecurringOrderId != null && o.DeliveryDate == date)
                .Select(o => o.RecurringOrderId!.Value)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var statusNew = await db.OrderStatuses.Where(s => s.Code == OrderStatusCodes.New).Select(s => s.Id).FirstAsync(cancellationToken);

        int created = 0, alreadyExisted = 0;
        foreach (var template in templates)
        {
            if (!RecurrenceRules.IsDue(template.Frequency, template.StartDate, template.IntervalDays,
                    RecurrenceRules.ParseWeekDays(template.WeekDays), date)) continue;
            if (existing.Contains(template.Id))
            {
                alreadyExisted++;
                continue;
            }

            // Вимкнений у довіднику товар не возимо; якщо не лишилось жодного — замовлення не створюємо.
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
            created++;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new RecurringGenerateResultDto(date, created, alreadyExisted);
    }
}
