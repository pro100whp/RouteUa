using Microsoft.AspNetCore.Mvc;

namespace RouteUa.Api.Controllers;

// Перевірка, що API запущене й відповідає. Використовується фронтендом і для ручної перевірки.
[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult GetHealth()
    {
        return Ok(new { status = "ok" });
    }
}
