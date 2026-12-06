namespace RouteUa.Application.Interfaces;

// Хешування паролів. У БД зберігається лише хеш, сам пароль — ніколи. Реалізація (BCrypt) — в Infrastructure.
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}
