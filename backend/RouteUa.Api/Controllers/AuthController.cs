using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Auth;
using RouteUa.Application.Services;

namespace RouteUa.Api.Controllers;

// Вхід у систему та дані поточного користувача.
[ApiController]
[Route("api")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly bool _isDemo;

    public AuthController(AuthService authService, IHostEnvironment environment, IConfiguration configuration)
    {
        _authService = authService;
        // Демо-режим: запуск для розробки або DEMO_MODE=true у .env (наприклад, на захисті).
        _isDemo = environment.IsDevelopment() || string.Equals(configuration["DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase);
    }

    // POST /api/auth/login — логін і пароль → JWT-токен.
    [AllowAnonymous]
    [HttpPost("auth/login")]
    public Task<Result<LoginResponseDto>> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        return _authService.Login(request, cancellationToken);
    }

    // GET /api/auth/demo-accounts — кнопки швидкого входу. Поза демо-режимом — порожній список, пароль нікуди не віддається.
    [AllowAnonymous]
    [HttpGet("auth/demo-accounts")]
    public async Task<List<DemoAccountDto>> GetDemoAccounts(CancellationToken cancellationToken)
    {
        return _isDemo ? await _authService.GetDemoAccounts(cancellationToken) : [];
    }

    // GET /api/me — хто я (за токеном).
    [HttpGet("me")]
    public Task<CurrentUserDto> GetMe(CancellationToken cancellationToken)
    {
        return _authService.GetCurrentUser(cancellationToken);
    }
}
