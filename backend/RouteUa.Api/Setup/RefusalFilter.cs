using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RouteUa.Application.Common;

namespace RouteUa.Api.Setup;

// Розгортає Result<T> із сервісів: значення → 200, відмова бізнес-правила → 400/409 з тим самим форматом помилки,
// що й у решти API. Винятків тут немає — тож відладчик не зупиняється і логи чисті.
public class RefusalFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult { Value: IServiceResult result }) return;
        context.Result = result.Refusal is { } refusal
            ? new ObjectResult(new { error = refusal.Message, details = refusal.Details ?? [], canForce = refusal.CanForce, alternative = refusal.Alternative })
                { StatusCode = refusal.StatusCode }
            : new OkObjectResult(result.BoxedValue);
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
