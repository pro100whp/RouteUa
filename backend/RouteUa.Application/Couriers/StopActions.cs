using RouteUa.Domain.Constants;

namespace RouteUa.Application.Couriers;

// Дії кур'єра із зупинкою: «На місці», «Доставлено», «Не вдалося».
public enum StopAction
{
    Arrived,
    Delivered,
    Failed,
}

// Що зробити з поточним статусом замовлення після дії кур'єра.
// NewStatus = null — нічого не змінювати (повтор тієї самої дії, наприклад із черги офлайн-відправки).
public record StopTransition(string? NewStatus, string? Error);

// Правила переходу статусів зупинки (чиста функція, без БД — легко тестувати).
// Заплановане → «На місці» (Arrived) → Доставлено / Не вдалося. Завершену зупинку змінити не можна.
public static class StopTransitions
{
    public static StopTransition Apply(string? currentStatus, StopAction action)
    {
        var target = action switch
        {
            StopAction.Arrived => OrderStatusCodes.Arrived,
            StopAction.Delivered => OrderStatusCodes.Delivered,
            _ => OrderStatusCodes.Failed,
        };

        // Повтор тієї самої дії — не помилка (офлайн-черга могла відправити двічі).
        if (currentStatus == target) return new StopTransition(null, null);
        // InDelivery — так «На місці» записувалось до етапу 10; вважаємо його тим самим станом.
        if (currentStatus == OrderStatusCodes.InDelivery && action == StopAction.Arrived) return new StopTransition(null, null);

        return currentStatus switch
        {
            OrderStatusCodes.Planned => new StopTransition(target, null),
            OrderStatusCodes.Arrived or OrderStatusCodes.InDelivery => new StopTransition(target, null),
            OrderStatusCodes.Delivered or OrderStatusCodes.Failed when action == StopAction.Arrived => new StopTransition(null, null),
            OrderStatusCodes.Delivered => new StopTransition(null, "Цю зупинку вже позначено як доставлену."),
            OrderStatusCodes.Failed => new StopTransition(null, "Цю зупинку вже позначено як «Не вдалося»."),
            OrderStatusCodes.Cancelled => new StopTransition(null, "Замовлення скасовано диспетчером — доставляти не потрібно."),
            _ => new StopTransition(null, "Замовлення ще не заплановано — зверніться до диспетчера."),
        };
    }

    // Зупинка завершена: більше дій з нею кур'єр не робить.
    public static bool IsFinished(string? status) =>
        status is OrderStatusCodes.Delivered or OrderStatusCodes.Failed or OrderStatusCodes.Cancelled;
}
