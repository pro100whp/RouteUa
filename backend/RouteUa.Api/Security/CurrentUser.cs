using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Infrastructure.Security;

namespace RouteUa.Api.Security;

// Реалізація ICurrentUser: читає дані користувача з claims перевіреного JWT-токена поточного запиту.
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int UserId => ReadInt(JwtSettings.UserIdClaim)
        ?? throw new UnauthorizedException("Потрібно увійти в систему.");

    public string Role => ReadClaim(JwtSettings.RoleClaim) ?? "";

    public int? BusinessId => ReadInt(JwtSettings.BusinessIdClaim);

    public int? CourierId => ReadInt(JwtSettings.CourierIdClaim);

    public int GetBusinessId() => BusinessId
        ?? throw new ForbiddenException("Ця дія доступна лише користувачам бізнесу.");

    private string? ReadClaim(string type) => _httpContextAccessor.HttpContext?.User.FindFirst(type)?.Value;

    private int? ReadInt(string type) => int.TryParse(ReadClaim(type), out var value) ? value : null;
}
