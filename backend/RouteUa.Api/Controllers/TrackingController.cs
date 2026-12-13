using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Tracking;
using RouteUa.Application.Services.Tracking;

namespace RouteUa.Api.Controllers;

// Публічна сторінка замовлення для клієнта (посилання /t/{токен} з Telegram-сповіщення) — без входу.
[ApiController]
[Route("api/track")]
[AllowAnonymous]
public class TrackingController(TrackingService trackingService) : ControllerBase
{
    [HttpGet("{token}")]
    public Task<TrackingDto> Get(string token, CancellationToken cancellationToken) => trackingService.Get(token, cancellationToken);
}
