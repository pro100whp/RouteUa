using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos;
using RouteUa.Application.Services;

namespace RouteUa.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly DatabaseHealthService _databaseHealthService;

    public HealthController(DatabaseHealthService databaseHealthService)
    {
        _databaseHealthService = databaseHealthService;
    }

    [HttpGet]
    public IActionResult GetHealth()
    {
        return Ok(new { status = "ok" });
    }

    [HttpGet("db")]
    public async Task<ActionResult<DatabaseHealthDto>> GetDatabaseHealth(CancellationToken cancellationToken)
    {
        var result = await _databaseHealthService.CheckDatabase(cancellationToken);
        if (result.Status != "ok")
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, result);
        }
        return Ok(result);
    }
}
