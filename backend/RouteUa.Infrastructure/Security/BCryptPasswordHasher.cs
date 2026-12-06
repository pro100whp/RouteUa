using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Security;

// Хешування паролів алгоритмом BCrypt (сіль усередині хеша, work factor 11 — як у seed.sql).
public class BCryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 11;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash) => BCrypt.Net.BCrypt.Verify(password, passwordHash);
}
