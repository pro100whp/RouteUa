using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Services.Planning;
using RouteUa.Application.Services.Reports;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Планування маршрутів на дату (диспетчер і власник). Дата в адресі — у форматі 2026-12-06.
[ApiController]
[Route("api/planning")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class PlanningController(
    PlanningService planningService, StopMoveService stopMoveService, PlanningQueryService queryService, CourierShiftService shiftService,
    RouteSheetService routeSheetService, ReplanService replanService) : ControllerBase
{
    // Сторінка дня: замовлення, план (якщо сформовано), дорожні події.
    [HttpGet("{date}")]
    public Task<PlanningDayDto> GetDay(DateOnly date, CancellationToken cancellationToken) =>
        queryService.GetDay(date, cancellationToken);

    // Сформувати маршрути (повторний виклик замінює чернетку). Хто працює — з блоку «Хто працює» (CourierShifts).
    [HttpPost("{date}/build")]
    public Task<PlanningDayDto> Build(DateOnly date, CancellationToken cancellationToken) =>
        planningService.BuildPlan(date, cancellationToken);

    // «Хто працює» на дату: зміна і машина кожного активного кур'єра.
    [HttpGet("{date}/shifts")]
    public Task<List<CourierShiftDto>> GetShifts(DateOnly date, CancellationToken cancellationToken) =>
        shiftService.GetShifts(date, cancellationToken);

    [HttpPut("{date}/shifts")]
    public Task<List<CourierShiftDto>> SaveShifts(DateOnly date, List<CourierShiftSaveDto> shifts, CancellationToken cancellationToken) =>
        shiftService.SaveShifts(date, shifts, cancellationToken);

    [HttpPost("{date}/dispatch")]
    public Task<PlanningDayDto> Dispatch(DateOnly date, CancellationToken cancellationToken) =>
        planningService.Dispatch(date, cancellationToken);

    // «Перепланувати залишок дня» (лише сьогоднішній відправлений план): недоставлені зупинки, кур'єри, які вибули.
    [HttpPost("{date}/replan")]
    public Task<PlanningDayDto> Replan(DateOnly date, ReplanDto dto, CancellationToken cancellationToken) =>
        replanService.Replan(date, dto, cancellationToken);

    // Ручна правка без переоптимізації: інший кур'єр / позиція.
    [HttpPost("stops/{stopId:int}/move")]
    public Task<PlanningDayDto> MoveStop(int stopId, StopMoveDto dto, CancellationToken cancellationToken) =>
        stopMoveService.MoveStop(stopId, dto, cancellationToken);

    // Лінія маршруту дорогами для карти.
    [HttpGet("routes/{routeId:int}/line")]
    public Task<RouteLineDto> GetRouteLine(int routeId, CancellationToken cancellationToken) =>
        queryService.GetRouteLine(routeId, cancellationToken);

    // Маршрутний лист кур'єра (PDF): зупинки по порядку, адреси, телефони, товари, позначки, QR-коди маршруту.
    [HttpGet("routes/{routeId:int}/sheet")]
    public async Task<IActionResult> GetRouteSheet(int routeId, CancellationToken cancellationToken)
    {
        var file = await routeSheetService.Build(routeId, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
