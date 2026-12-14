using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Auth;

// Запит на вхід: POST /api/auth/login.
public class LoginRequestDto
{
    [Required(ErrorMessage = "Введіть логін")]
    public string Login { get; set; } = "";

    [Required(ErrorMessage = "Введіть пароль")]
    public string Password { get; set; } = "";
}

// Поточний користувач: GET /api/me (і частина відповіді на вхід).
public record CurrentUserDto(
    int Id,
    string Login,
    string FullName,
    string Role,
    string RoleName,
    int? BusinessId,
    string? BusinessName,
    int? CourierId);

// Кнопка швидкого входу на сторінці входу (лише демо-режим).
public record DemoAccountDto(string Login, string Password, string Label, string FullName, string Role);

// Відповідь на вхід: токен, коли він закінчиться, і хто увійшов.
public record LoginResponseDto(string Token, DateTime ExpiresAt, CurrentUserDto User);
