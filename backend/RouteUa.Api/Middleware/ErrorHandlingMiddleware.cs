using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Exceptions;

namespace RouteUa.Api.Middleware;

// Глобальний обробник помилок: перехоплює будь-який виняток із контролерів і сервісів
// і повертає клієнту зрозумілий український текст у форматі { error: "..." }.
//  - AppException (наші винятки з Application) → їхній код і текст;
//  - помилки БД (FK, UNIQUE, CHECK) → 400/409 з поясненням;
//  - БД недоступна → 503;
//  - усе інше → 500 без технічних подробиць (подробиці — лише в лог).
public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException exception)
        {
            await ErrorResponse.Write(context.Response, exception.StatusCode, exception.Message);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException sqlException
                                                  && DatabaseErrorTranslator.Translate(sqlException) is { } translated)
        {
            _logger.LogWarning(exception, "Помилка обмеження БД: {Message}", sqlException.Message);
            await ErrorResponse.Write(context.Response, translated.StatusCode, translated.Message);
        }
        catch (SqlException exception)
        {
            _logger.LogError(exception, "База даних недоступна");
            await ErrorResponse.Write(context.Response, StatusCodes.Status503ServiceUnavailable,
                "База даних тимчасово недоступна. Спробуйте пізніше.");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Клієнт сам перервав запит (закрив сторінку) — відповідати нікому.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Необроблена помилка під час запиту {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await ErrorResponse.Write(context.Response, StatusCodes.Status500InternalServerError,
                "Сталася внутрішня помилка сервера. Спробуйте ще раз пізніше.");
        }
    }
}
