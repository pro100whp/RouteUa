using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Auth;
using RouteUa.Application.Services;

namespace RouteUa.Api.Controllers;

[ApiController]
[Route("api")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly bool _isDemo;

    public AuthController(AuthService authService, DemoMode demo)
    {
        _authService = authService;
        _isDemo = demo.IsOn;
    }

    [AllowAnonymous]
    [HttpGet("auth/demo-mode")]
    public bool GetDemoMode() => _isDemo;

    [AllowAnonymous]
    [HttpPost("auth/login")]
    public Task<Result<LoginResponseDto>> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        return _authService.Login(request, cancellationToken);
    }

    [AllowAnonymous]
    [HttpGet("auth/demo-accounts")]
    public async Task<List<DemoAccountDto>> GetDemoAccounts(CancellationToken cancellationToken)
    {
        return _isDemo ? await _authService.GetDemoAccounts(cancellationToken) : [];
    }

    [HttpGet("me")]
    public Task<CurrentUserDto> GetMe(CancellationToken cancellationToken)
    {
        return _authService.GetCurrentUser(cancellationToken);
    }
}
