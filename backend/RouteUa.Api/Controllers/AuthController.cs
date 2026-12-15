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

    // Демо-режим (DemoMode): запуск для розробки або DEMO_MODE=true у .env (наприклад, на захисті).
    public AuthController(AuthService authService, DemoMode demo)
    {
        _authService = authService;
        _isDemo = demo.IsOn;
    }

    // GET /api/auth/demo-mode — чи показувати демо-дії (наприклад, «Скинути день (демо)» на «Плануванні»).
    [AllowAnonymous]
    [HttpGet("auth/demo-mode")]
    public bool GetDemoMode() => _isDemo;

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
