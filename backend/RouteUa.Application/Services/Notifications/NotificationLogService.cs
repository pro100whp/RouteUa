using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Notifications;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.Planning;

namespace RouteUa.Application.Services.Notifications;

// «Журнал сповіщень» за день — без окремої таблиці:
//   записи OrderStatusHistory з коментарем «сповіщено: …» (що, кому і коли надіслали)
//   + RouteStops.NotifiedAt (скільки зупинок відправлених планів дня отримали сповіщення).
public class NotificationLogService(IAppDbContext db, ICurrentUser currentUser, INotificationSender sender, ITelegramBot bot)
{
    public async Task<NotificationLogDto> GetLog(DateOnly date, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var fromUtc = KyivClock.ToUtc(date, TimeOnly.MinValue);
        var toUtc = KyivClock.ToUtc(date.AddDays(1), TimeOnly.MinValue);

        var rows = await db.OrderStatusHistories
            .Where(h => h.Order.BusinessId == businessId && h.ChangedAt >= fromUtc && h.ChangedAt < toUtc
                        && h.Reason != null && h.Reason.StartsWith(NotificationTexts.HistoryPrefix))
            .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Select(h => new { h.Id, h.ChangedAt, h.OrderId, h.Order.DeliveryDate, h.Order.CustomerAddress.Customer.FullName, h.Reason })
            .ToListAsync(cancellationToken);

        var stops = await db.RouteStops
            .Where(s => s.Route.RoutePlan.BusinessId == businessId && s.Route.RoutePlan.PlanDate == date
                        && s.Route.RoutePlan.Status != PlanningService.DraftStatus)
            .Select(s => s.NotifiedAt)
            .ToListAsync(cancellationToken);
        var linked = await db.Customers.CountAsync(c => c.BusinessId == businessId && c.TelegramChatId != null, cancellationToken);

        return new NotificationLogDto(date, sender.Channel, bot.IsConfigured, stops.Count, stops.Count(n => n != null), linked,
            rows.Select(r =>
            {
                var (channel, text) = Split(r.Reason!);
                return new NotificationLogRowDto(r.Id, DateTime.SpecifyKind(r.ChangedAt, DateTimeKind.Utc), r.OrderId, r.DeliveryDate,
                    r.FullName, channel, text);
            }).ToList());
    }

    // «сповіщено: Telegram — текст» → («Telegram», «текст»).
    public static (string Channel, string Text) Split(string reason)
    {
        var body = reason[NotificationTexts.HistoryPrefix.Length..];
        var dash = body.IndexOf(" — ", StringComparison.Ordinal);
        return dash < 0 ? (body, "") : (body[..dash], body[(dash + 3)..]);
    }
}
