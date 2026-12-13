using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Services.RecurringOrders;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Регулярні замовлення (шаблони): періодичність, товари, вікно, активний / пауза.
// Замовлення з них щоранку створює фоновий сервіс; кнопка «Створити на дату» робить те саме вручну.
[ApiController]
[Route("api/recurring-orders")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class RecurringOrdersController(RecurringOrderService service) : ControllerBase
{
    [HttpGet]
    public Task<List<RecurringOrderDto>> GetAll(CancellationToken cancellationToken) => service.GetAll(cancellationToken);

    [HttpPost]
    public Task<RecurringOrderDto> Create(RecurringOrderSaveDto dto, CancellationToken cancellationToken) =>
        service.Create(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<RecurringOrderDto> Update(int id, RecurringOrderSaveDto dto, CancellationToken cancellationToken) =>
        service.Update(id, dto, cancellationToken);

    [HttpPost("{id:int}/active")]
    public Task<RecurringOrderDto> SetActive(int id, RecurringOrderActiveDto dto, CancellationToken cancellationToken) =>
        service.SetActive(id, dto.IsActive, cancellationToken);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.Delete(id, cancellationToken);
        return NoContent();
    }

    // POST /api/recurring-orders/generate/2026-12-14 — створити замовлення з шаблонів на дату (без дублів).
    [HttpPost("generate/{date}")]
    public Task<RecurringGenerateResultDto> Generate(DateOnly date, CancellationToken cancellationToken) =>
        service.Generate(date, cancellationToken);
}
