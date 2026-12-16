using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Auth;

public class LoginRequestDto
{
    [Required(ErrorMessage = "Введіть логін")]
    public string Login { get; set; } = "";

    [Required(ErrorMessage = "Введіть пароль")]
    public string Password { get; set; } = "";
}

public record CurrentUserDto(
    int Id,
    string Login,
    string FullName,
    string Role,
    string RoleName,
    int? BusinessId,
    string? BusinessName,
    int? CourierId);

public record DemoAccountDto(string Login, string Password, string Label, string FullName, string Role);

public record LoginResponseDto(string Token, DateTime ExpiresAt, CurrentUserDto User);
