using System.Net;

namespace RouteUa.Api.Middleware;

// Глобальний обробник помилок: перехоплює будь-який необроблений виняток,
// пише його в лог і повертає клієнту зрозуміле українське повідомлення у форматі { error: "..." }.
// Заготовка: на наступних етапах тут з'являться окремі гілки для наших власних винятків
// (наприклад, «не знайдено» → 404, «некоректні дані» → 400).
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
        catch (Exception exception)
        {
            _logger.LogError(exception, "Необроблена помилка під час запиту {Method} {Path}",
                context.Request.Method, context.Request.Path);

            // Деталі винятку клієнту не показуємо — лише загальний текст.
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Сталася внутрішня помилка сервера. Спробуйте ще раз пізніше."
            });
        }
    }
}
