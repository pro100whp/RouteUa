using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace RouteUa.Infrastructure.Security;

// Налаштування JWT: issuer/audience/термін — з appsettings.json (секція "Jwt"),
// секретний ключ — зі змінної JWT_SECRET (.env). Використовується і для видачі, і для перевірки токена.
public class JwtSettings
{
    // Назви claims у токені (короткі й зрозумілі, без довгих URI від Microsoft).
    public const string UserIdClaim = "userId";
    public const string LoginClaim = "login";
    public const string RoleClaim = "role";
    public const string BusinessIdClaim = "businessId";
    public const string CourierIdClaim = "courierId";

    public string Issuer { get; init; } = "RouteUA";
    public string Audience { get; init; } = "RouteUA";
    public int ExpiresHours { get; init; } = 12;
    public SymmetricSecurityKey SigningKey { get; init; } = null!;

    public static JwtSettings FromConfiguration(IConfiguration configuration)
    {
        var secret = configuration["JWT_SECRET"];
        // HMAC-SHA256 потребує ключ щонайменше 256 біт (32 байти).
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("Не задано JWT_SECRET (мінімум 32 символи) у файлі .env у корені репозиторію.");
        }

        var section = configuration.GetSection("Jwt");
        return new JwtSettings
        {
            Issuer = section["Issuer"] ?? "RouteUA",
            Audience = section["Audience"] ?? "RouteUA",
            ExpiresHours = int.TryParse(section["ExpiresHours"], out var hours) ? hours : 12,
            SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
        };
    }
}
