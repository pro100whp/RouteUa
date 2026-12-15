using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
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
    PlanningService planningService, PlanEditService editService, PlanOptionsService optionsService, PlanningQueryService queryService, CourierShiftService shiftService,
    RouteSheetService routeSheetService, ReplanService replanService, CourierDropService dropService, DemoDayResetService demoResetService) : ControllerBase
{
    // Сторінка дня: замовлення, план (якщо сформовано), дорожні події.
    [HttpGet("{date}")]
    public Task<PlanningDayDto> GetDay(DateOnly date, CancellationToken cancellationToken) =>
        queryService.GetDay(date, cancellationToken);

    // Сформувати маршрути (повторний виклик замінює чернетку). Хто працює — з блоку «Хто працює» (CourierShifts).
    // Ручні рішення диспетчера зберігаються; resetManual=true — забути їх.
    [HttpPost("{date}/build")]
    public Task<Result<PlanningDayDto>> Build(DateOnly date, [FromQuery] bool resetManual, CancellationToken cancellationToken) =>
        planningService.BuildPlan(date, resetManual, cancellationToken);

    // «Хто працює» на дату: зміна і машина кожного активного кур'єра.
    [HttpGet("{date}/shifts")]
    public Task<List<CourierShiftDto>> GetShifts(DateOnly date, CancellationToken cancellationToken) =>
        shiftService.GetShifts(date, cancellationToken);

    [HttpPut("{date}/shifts")]
    public Task<Result<List<CourierShiftDto>>> SaveShifts(DateOnly date, List<CourierShiftSaveDto> shifts, CancellationToken cancellationToken) =>
        shiftService.SaveShifts(date, shifts, cancellationToken);

    [HttpPost("{date}/dispatch")]
    public Task<Result<PlanningDayDto>> Dispatch(DateOnly date, CancellationToken cancellationToken) =>
        planningService.Dispatch(date, cancellationToken);

    // Повернути відправлений план у чернетку (доки кур'єри не виїхали).
    [HttpPost("{date}/recall")]
    public Task<Result<PlanningDayDto>> Recall(DateOnly date, CancellationToken cancellationToken) =>
        planningService.Recall(date, cancellationToken);

    // «Скинути день (демо)»: план, маршрути, статуси доставок і виплати на дату видаляються, замовлення — знову «Нові».
    // Лише в демо-режимі (інакше 403).
    [HttpPost("{date}/demo-reset")]
    public Task<Result<PlanningDayDto>> DemoReset(DateOnly date, CancellationToken cancellationToken) =>
        demoResetService.Reset(date, cancellationToken);

    // «Перепланувати залишок дня» (лише сьогоднішній відправлений план): недоставлені зупинки, кур'єри, які вибули.
    [HttpPost("{date}/replan")]
    public Task<Result<PlanningDayDto>> Replan(DateOnly date, ReplanDto dto, CancellationToken cancellationToken) =>
        replanService.Replan(date, dto, cancellationToken);

    // «Кур'єр вибув (захворів / зламалась машина)»: закінчити його зміну і, за бажанням, передати його зупинки іншим.
    [HttpPost("{date}/couriers/{courierId:int}/drop")]
    public Task<Result<PlanningDayDto>> DropCourier(DateOnly date, int courierId, DropCourierDto dto, CancellationToken cancellationToken) =>
        dropService.Drop(date, courierId, dto, cancellationToken);

    // --- Ручні зміни чернетки. Порушено правило → 409 з наслідками і canForce: можна повторити з force=true. ---

    // Куди можна поставити кожне замовлення, а куди — ні і чому.
    [HttpGet("{date}/options")]
    public Task<Result<PlanOptionsDto>> GetOptions(DateOnly date, CancellationToken cancellationToken) =>
        optionsService.GetOptions(date, cancellationToken);

    // Додати / перенести замовлення в маршрут (кур'єр, місце).
    [HttpPost("{date}/orders/{orderId:int}/place")]
    public Task<Result<PlanEditResultDto>> Place(DateOnly date, int orderId, PlaceOrderDto dto, CancellationToken cancellationToken) =>
        editService.Place(date, orderId, dto, cancellationToken);

    [HttpPost("{date}/orders/place-many")]
    public Task<Result<PlanEditResultDto>> PlaceMany(DateOnly date, PlaceManyDto dto, CancellationToken cancellationToken) =>
        editService.PlaceMany(date, dto, cancellationToken);

    [HttpPost("{date}/orders/{orderId:int}/remove")]
    public Task<Result<PlanEditResultDto>> Remove(DateOnly date, int orderId, CancellationToken cancellationToken) =>
        editService.Remove(date, orderId, cancellationToken);

    [HttpPost("{date}/orders/{orderId:int}/unpin")]
    public Task<Result<PlanEditResultDto>> Unpin(DateOnly date, int orderId, CancellationToken cancellationToken) =>
        editService.Unpin(date, orderId, cancellationToken);

    [HttpPut("{date}/orders/{orderId:int}/window")]
    public Task<Result<PlanEditResultDto>> ChangeWindow(DateOnly date, int orderId, OrderWindowDto dto, CancellationToken cancellationToken) =>
        editService.ChangeWindow(date, orderId, dto, cancellationToken);

    [HttpPost("{date}/orders/move-date")]
    public Task<Result<PlanEditResultDto>> MoveToDate(DateOnly date, MoveToDateDto dto, CancellationToken cancellationToken) =>
        editService.MoveToDate(date, dto, cancellationToken);

    [HttpPost("{date}/undo")]
    public Task<Result<PlanEditResultDto>> Undo(DateOnly date, CancellationToken cancellationToken) =>
        editService.Undo(date, cancellationToken);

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
