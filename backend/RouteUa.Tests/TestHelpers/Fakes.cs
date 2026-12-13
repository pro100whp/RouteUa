using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;

namespace RouteUa.Tests.TestHelpers;

// Прості підробки інтерфейсів для тестів — без справжнього JWT і BCrypt.

public class FakeCurrentUser : ICurrentUser
{
    public int UserId { get; set; } = 1;
    public string Role { get; set; } = "Owner";
    public int? BusinessId { get; set; } = 1;
    public int? CourierId { get; set; }

    public int GetBusinessId() => BusinessId ?? throw new ForbiddenException("Немає бізнесу");
}

// «Хеш» = "hash:" + пароль — достатньо, щоб перевірити логіку сервісу.
public class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;
    public bool Verify(string password, string passwordHash) => passwordHash == "hash:" + password;
}

// Запам'ятовує, з якими даними просили створити токен.
public class FakeTokenService : ITokenService
{
    public TokenUserData? LastUser { get; private set; }

    public (string Token, DateTime ExpiresAt) CreateToken(TokenUserData user)
    {
        LastUser = user;
        return ("test-token", DateTime.UtcNow.AddHours(1));
    }
}

// Сповіщення клієнтам: нічого не надсилає, лише запам'ятовує. Як Telegram — пише лише прив'язаним клієнтам.
public class FakeNotificationSender : RouteUa.Application.Interfaces.INotificationSender
{
    public List<(string Customer, string Text)> Sent { get; } = [];

    public string Channel => "Telegram";

    public bool CanSend(RouteUa.Domain.Entities.Customer customer) => customer.TelegramChatId != null;

    public Task<bool> Send(RouteUa.Domain.Entities.Customer customer, string text, CancellationToken cancellationToken)
    {
        Sent.Add((customer.FullName, text));
        return Task.FromResult(true);
    }
}

// Відстані по прямій замість OSRM — для тестів, де потрібна матриця.
public class StraightLineDistanceProvider : IDistanceProvider
{
    public Task<RouteUa.Application.Planning.TravelMatrix> GetMatrix(IReadOnlyList<RouteUa.Application.Planning.GeoPoint> points,
        CancellationToken cancellationToken) =>
        Task.FromResult(RouteUa.Application.Planning.StraightLineDistances.Build(points));

    public Task<List<RouteUa.Application.Planning.GeoPoint>?> GetRouteLine(IReadOnlyList<RouteUa.Application.Planning.GeoPoint> points,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<RouteUa.Application.Planning.GeoPoint>?>(null);
}
