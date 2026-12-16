namespace RouteUa.Application.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }

    protected AppException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

public class UnauthorizedException(string message) : AppException(401, message);

public class ForbiddenException(string message) : AppException(403, message);

// 404 — запис не знайдено (або він належить іншому бізнесу — для користувача це те саме).
public class NotFoundException(string message) : AppException(404, message);
