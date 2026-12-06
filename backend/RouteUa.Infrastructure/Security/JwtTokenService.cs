using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Security;

// Створює підписаний JWT-токен з даними користувача (id, роль, бізнес, кур'єр).
public class JwtTokenService : ITokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(JwtSettings settings)
    {
        _settings = settings;
    }

    public (string Token, DateTime ExpiresAt) CreateToken(TokenUserData user)
    {
        var claims = new List<Claim>
        {
            new(JwtSettings.UserIdClaim, user.UserId.ToString()),
            new(JwtSettings.LoginClaim, user.Login),
            new(JwtSettings.RoleClaim, user.Role),
        };
        // businessId і courierId додаємо лише якщо вони є (у адміна платформи немає бізнесу).
        if (user.BusinessId.HasValue)
        {
            claims.Add(new Claim(JwtSettings.BusinessIdClaim, user.BusinessId.Value.ToString()));
        }
        if (user.CourierId.HasValue)
        {
            claims.Add(new Claim(JwtSettings.CourierIdClaim, user.CourierId.Value.ToString()));
        }

        var expiresAt = DateTime.UtcNow.AddHours(_settings.ExpiresHours);
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(_settings.SigningKey, SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return (token, expiresAt);
    }
}
