namespace RouteUa.Api.Middleware;

public static class ErrorResponse
{
    public static Task Write(HttpResponse response, int statusCode, string error, IEnumerable<string>? details = null)
    {
        response.StatusCode = statusCode;
        return response.WriteAsJsonAsync(new { error, details });
    }
}
