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
        context.Result = context.Result switch
        {
            ObjectResult { Value: Refusal refusal } => ToResponse(refusal),   // дія без результату: Task<Refusal?> (null → 204)
            ObjectResult { Value: IServiceResult { Refusal: { } refusal } } => ToResponse(refusal),
            ObjectResult { Value: IServiceResult result } => new OkObjectResult(result.BoxedValue),
            _ => context.Result,
        };
    }

    private static ObjectResult ToResponse(Refusal refusal) =>
        new(new { error = refusal.Message, details = refusal.Details ?? [], canForce = refusal.CanForce, alternative = refusal.Alternative })
        {
            StatusCode = refusal.StatusCode,
        };

    public void OnResultExecuted(ResultExecutedContext context) { }
}
