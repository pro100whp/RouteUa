using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Auth;
using RouteUa.Application.Services;

namespace RouteUa.Api.Controllers;

// Вхід у систему та дані поточного користувача.
[ApiController]
[Route("api")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    // POST /api/auth/login — логін і пароль → JWT-токен.
    [AllowAnonymous]
    [HttpPost("auth/login")]
    public Task<LoginResponseDto> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        return _authService.Login(request, cancellationToken);
    }

    // GET /api/me — хто я (за токеном).
    [HttpGet("me")]
    public Task<CurrentUserDto> GetMe(CancellationToken cancellationToken)
    {
        return _authService.GetCurrentUser(cancellationToken);
    }
}
