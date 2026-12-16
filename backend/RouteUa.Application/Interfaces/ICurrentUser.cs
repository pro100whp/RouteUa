namespace RouteUa.Application.Interfaces;

public interface ICurrentUser
{
    int UserId { get; }
    string Role { get; }
    int? BusinessId { get; }
    int? CourierId { get; }

    int GetBusinessId();
}
