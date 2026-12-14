using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Застосунок кур'єра (PWA): лише роль Courier і лише СВІЙ маршрут (CourierId з JWT).
[ApiController]
[Route("api/courier")]
[Authorize(Roles = RoleCodes.Courier)]
public class CourierController(
    CourierRouteService routeService, CourierStopService stopService, CourierActivityService activityService) : ControllerBase
{
    // Мій маршрут на сьогодні: зміна, машина, зупинки по порядку.
    [HttpGet("today")]
    public Task<CourierTodayDto> GetToday(CancellationToken cancellationToken) => routeService.GetToday(cancellationToken);

    // Лінія маршруту дорогами для міні-карти.
    [HttpGet("today/line")]
    public Task<RouteLineDto> GetRouteLine(CancellationToken cancellationToken) => routeService.GetRouteLine(cancellationToken);

    [HttpPost("stops/{id:int}/arrived")]
    public Task<Result<CourierTodayDto>> Arrived(int id, CourierStopActionDto dto, CancellationToken cancellationToken) =>
        stopService.MarkArrived(id, dto, cancellationToken);

    [HttpPost("stops/{id:int}/delivered")]
    public Task<Result<CourierTodayDto>> Delivered(int id, CourierStopActionDto dto, CancellationToken cancellationToken) =>
        stopService.MarkDelivered(id, dto, cancellationToken);

    // «Не вдалося» з причиною: NotHome, Refused, NoAccess, Other.
    [HttpPost("stops/{id:int}/failed")]
    public Task<Result<CourierTodayDto>> Failed(int id, CourierFailDto dto, CancellationToken cancellationToken) =>
        stopService.MarkFailed(id, dto, cancellationToken);

    // Нотатка до адреси (бачать усі кур'єри бізнесу).
    [HttpPost("addresses/{id:int}/notes")]
    public Task<Result<AddressNoteDto>> AddNote(int id, AddressNoteCreateDto dto, CancellationToken cancellationToken) =>
        activityService.AddNote(id, dto, cancellationToken);

    // Остання позиція (фронт шле раз на 2 хв, поки маршрут не завершено).
    [HttpPost("location")]
    public Task<Result<bool>> SaveLocation(CourierLocationDto dto, CancellationToken cancellationToken) => activityService.SaveLocation(dto, cancellationToken);
}
