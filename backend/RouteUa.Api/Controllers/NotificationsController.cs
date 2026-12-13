using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Notifications;
using RouteUa.Application.Services.Notifications;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Сповіщення клієнтам: журнал за день і прив'язка клієнта до Telegram-бота (посилання + QR у картці клієнта).
[ApiController]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class NotificationsController(NotificationLogService logService, TelegramLinkService linkService) : ControllerBase
{
    // GET /api/notifications/2026-12-13 — журнал сповіщень за день.
    [HttpGet("api/notifications/{date}")]
    public Task<NotificationLogDto> GetLog(DateOnly date, CancellationToken cancellationToken) =>
        logService.GetLog(date, cancellationToken);

    [HttpGet("api/customers/{id:int}/telegram")]
    public Task<TelegramLinkDto> GetTelegramLink(int id, CancellationToken cancellationToken) =>
        linkService.GetLink(id, cancellationToken);

    [HttpDelete("api/customers/{id:int}/telegram")]
    public Task<TelegramLinkDto> UnlinkTelegram(int id, CancellationToken cancellationToken) =>
        linkService.Unlink(id, cancellationToken);
}
