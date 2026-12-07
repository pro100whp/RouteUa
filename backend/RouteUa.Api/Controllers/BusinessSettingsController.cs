using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Business;
using RouteUa.Application.Services;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Налаштування бізнесу: читати — власник і диспетчер, змінювати — лише власник.
[ApiController]
[Route("api/business/settings")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class BusinessSettingsController(BusinessSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    public Task<BusinessSettingsDto> GetSettings(CancellationToken cancellationToken) => settingsService.GetSettings(cancellationToken);

    [HttpPut]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<BusinessSettingsDto> SaveSettings(BusinessSettingsSaveDto dto, CancellationToken cancellationToken) =>
        settingsService.SaveSettings(dto, cancellationToken);
}
