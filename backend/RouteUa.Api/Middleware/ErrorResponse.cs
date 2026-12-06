namespace RouteUa.Api.Middleware;

// Єдиний формат помилки для фронтенду: { error: "головний текст", details: ["...", "..."] }.
public static class ErrorResponse
{
    public static Task Write(HttpResponse response, int statusCode, string error, IEnumerable<string>? details = null)
    {
        response.StatusCode = statusCode;
        return response.WriteAsJsonAsync(new { error, details });
    }
}
