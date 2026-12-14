using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Outages;
using RouteUa.Application.Services.Outages;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Графіки відключень світла для будинків дня: перегляд, «Оновити з ДТЕК», ручне введення.
[ApiController]
[Route("api/outages")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class OutagesController(OutageScheduleService outageService) : ControllerBase
{
    [HttpGet("{date}")]
    public Task<OutageDayDto> GetDay(DateOnly date, CancellationToken cancellationToken) => outageService.GetDay(date, cancellationToken);

    // auto=true — перед «Сформувати маршрути»: оновити лише те, що старше за 6 год.
    [HttpPost("{date}/refresh")]
    public Task<Result<OutageRefreshResultDto>> Refresh(DateOnly date, [FromQuery] bool auto, CancellationToken cancellationToken) =>
        outageService.Refresh(date, cancellationToken, auto);

    [HttpPost("manual")]
    public Task<Result<OutageDayDto>> AddManual(ManualOutageDto dto, CancellationToken cancellationToken) => outageService.AddManual(dto, cancellationToken);

    [HttpDelete("{id:int}")]
    public Task<Result<OutageDayDto>> DeleteManual(int id, CancellationToken cancellationToken) => outageService.DeleteManual(id, cancellationToken);
}
