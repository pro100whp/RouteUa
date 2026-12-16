using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Services.RecurringOrders;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

[ApiController]
[Route("api/recurring-orders")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class RecurringOrdersController(RecurringOrderService service) : ControllerBase
{
    [HttpGet]
    public Task<List<RecurringOrderDto>> GetAll(CancellationToken cancellationToken) => service.GetAll(cancellationToken);

    [HttpGet("tomorrow")]
    public Task<RecurringTomorrowDto> GetTomorrow(CancellationToken cancellationToken) => service.GetTomorrow(cancellationToken);

    [HttpPost]
    public Task<Result<RecurringSavedDto>> Create(RecurringOrderSaveDto dto, CancellationToken cancellationToken) =>
        service.Create(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<Result<RecurringSavedDto>> Update(int id, RecurringOrderSaveDto dto, CancellationToken cancellationToken) =>
        service.Update(id, dto, cancellationToken);

    [HttpPost("{id:int}/active")]
    public Task<RecurringSavedDto> SetActive(int id, RecurringOrderActiveDto dto, CancellationToken cancellationToken) =>
        service.SetActive(id, dto.IsActive, cancellationToken);

    [HttpDelete("{id:int}")]
    public Task<Refusal?> Delete(int id, CancellationToken cancellationToken) => service.Delete(id, cancellationToken);

    [HttpPost("generate/{date}")]
    public Task<Result<RecurringGenerateResultDto>> Generate(DateOnly date, CancellationToken cancellationToken) =>
        service.Generate(date, cancellationToken);
}
