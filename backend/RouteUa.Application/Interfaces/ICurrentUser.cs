namespace RouteUa.Application.Interfaces;

// Хто зараз виконує запит (дані з JWT). Реалізація — в API (читає claims з HttpContext).
// Сервіси беруть звідси BusinessId, щоб кожен бізнес бачив лише свої дані.
public interface ICurrentUser
{
    int UserId { get; }
    string Role { get; }
    int? BusinessId { get; }
    int? CourierId { get; }

    // BusinessId для запитів до даних бізнесу. Якщо користувач без бізнесу (адмін платформи) — 403.
    int GetBusinessId();
}
