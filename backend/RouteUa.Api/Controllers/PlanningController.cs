using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Планування маршрутів на дату (диспетчер і власник). Дата в адресі — у форматі 2026-12-06.
[ApiController]
[Route("api/planning")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class PlanningController(PlanningService planningService, StopMoveService stopMoveService, PlanningQueryService queryService) : ControllerBase
{
    // Сторінка дня: замовлення, план (якщо сформовано), дорожні події.
    [HttpGet("{date}")]
    public Task<PlanningDayDto> GetDay(DateOnly date, CancellationToken cancellationToken) =>
        queryService.GetDay(date, cancellationToken);

    // Сформувати маршрути (повторний виклик замінює чернетку). Тіло необов'язкове.
    [HttpPost("{date}/build")]
    public Task<PlanningDayDto> Build(DateOnly date, [FromBody] PlanBuildRequestDto? request, CancellationToken cancellationToken) =>
        planningService.BuildPlan(date, request ?? new PlanBuildRequestDto(), cancellationToken);

    [HttpPost("{date}/dispatch")]
    public Task<PlanningDayDto> Dispatch(DateOnly date, CancellationToken cancellationToken) =>
        planningService.Dispatch(date, cancellationToken);

    // Ручна правка без переоптимізації: інший кур'єр / позиція.
    [HttpPost("stops/{stopId:int}/move")]
    public Task<PlanningDayDto> MoveStop(int stopId, StopMoveDto dto, CancellationToken cancellationToken) =>
        stopMoveService.MoveStop(stopId, dto, cancellationToken);

    // Лінія маршруту дорогами для карти.
    [HttpGet("routes/{routeId:int}/line")]
    public Task<RouteLineDto> GetRouteLine(int routeId, CancellationToken cancellationToken) =>
        queryService.GetRouteLine(routeId, cancellationToken);
}
