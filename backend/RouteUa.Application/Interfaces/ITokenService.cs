namespace RouteUa.Application.Interfaces;

// Дані, які записуються в JWT-токен після успішного входу.
public record TokenUserData(int UserId, string Login, string Role, int? BusinessId, int? CourierId);

// Створення JWT-токена. Реалізація — в Infrastructure (секретний ключ з .env).
public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(TokenUserData user);
}
