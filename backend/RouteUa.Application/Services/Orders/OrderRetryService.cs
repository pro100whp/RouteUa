using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Orders;

// Повторні спроби невдалих доставок.
// Кур'єр позначив «Не вдалося» → створюємо нове замовлення на наступний день (Source = Retry) з тими самими товарами,
// позначкою «повторна спроба» і причиною в коментарі. Невдале замовлення лишається «Не вдалося» (для звітів).
// Ліміт — 2 повторні спроби; далі нічого не створюємо: замовлення «потребує уваги диспетчера».
public static class RetryRules
{
    public const int MaxRetries = 2;
    private const string Marker = "Повторна спроба";
    private const string Separator = " | ";

    // Чи можна автоматично створити ще одну спробу після невдалого замовлення з таким номером спроби.
    public static bool CanRetry(int retryNumber) => retryNumber < MaxRetries;

    // Коментар нового замовлення: кур'єр і диспетчер одразу бачать, що це повтор і чому.
    public static string Comment(int retryNumber, int failedOrderId, string reason, string? oldComment)
    {
        var text = $"{Marker} {retryNumber} з {MaxRetries} — №{failedOrderId}: {reason}";
        // Коментар клієнта йде після « | »; попередню позначку «Повторна спроба …» не повторюємо.
        var rest = oldComment?.Trim();
        if (rest?.StartsWith(Marker, StringComparison.Ordinal) == true)
            rest = rest.Contains(Separator) ? rest[(rest.IndexOf(Separator, StringComparison.Ordinal) + Separator.Length)..] : null;
        if (!string.IsNullOrEmpty(rest)) text += Separator + rest;
        return text.Length > 500 ? text[..497] + "…" : text;
    }
}

public class OrderRetryService(IAppDbContext db)
{
    // Створює повторну спробу невдалого замовлення на дату (без SaveChanges).
    // null — уже є повторна спроба або (якщо ignoreLimit = false) вичерпано ліміт.
    public async Task<Order?> CreateRetry(int failedOrderId, DateOnly date, string reason, int? userId, bool ignoreLimit,
        CancellationToken cancellationToken)
    {
        var failed = await db.Orders.Include(o => o.OrderItems)
            .FirstAsync(o => o.Id == failedOrderId, cancellationToken);
        if (!ignoreLimit && !RetryRules.CanRetry(failed.RetryNumber)) return null;
        if (await db.Orders.AnyAsync(o => o.RetryOfOrderId == failed.Id, cancellationToken)) return null;

        var number = failed.RetryNumber + 1;
        var retry = new Order
        {
            BusinessId = failed.BusinessId,
            CustomerAddressId = failed.CustomerAddressId,
            DeliveryDate = date,
            WindowFrom = failed.WindowFrom,
            WindowTo = failed.WindowTo,
            Comment = RetryRules.Comment(number, failed.Id, reason, failed.Comment),
            Source = OrderSources.Retry,
            TrackingToken = RandomCodes.TrackingToken(),
            RetryOfOrderId = failed.Id,
            RetryNumber = number,
            DispatcherNote = failed.DispatcherNote,
            CreatedAt = DateTime.UtcNow,
        };
        // Ті самі товари за тією самою ціною — клієнт уже погодився на неї.
        foreach (var item in failed.OrderItems)
            retry.OrderItems.Add(new OrderItem { ProductId = item.ProductId, Quantity = item.Quantity, UnitPrice = item.UnitPrice });
        db.Orders.Add(retry);

        var statusNew = await db.OrderStatuses.Where(s => s.Code == OrderStatusCodes.New).Select(s => s.Id).FirstAsync(cancellationToken);
        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            Order = retry,
            OrderStatusId = statusNew,
            ChangedAt = DateTime.UtcNow,
            ChangedByUserId = userId,
            Reason = $"Повторна спроба {number} після невдалої доставки №{failed.Id}",
        });
        return retry;
    }
}
