namespace RouteUa.Application.Interfaces;

public record TokenUserData(int UserId, string Login, string Role, int? BusinessId, int? CourierId);

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(TokenUserData user);
}
