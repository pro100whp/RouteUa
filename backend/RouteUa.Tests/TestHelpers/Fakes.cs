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
