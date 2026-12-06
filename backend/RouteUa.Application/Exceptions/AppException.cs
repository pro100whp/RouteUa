namespace RouteUa.Application.Exceptions;

// Базовий виняток застосунку: містить HTTP-код і текст для користувача (українською).
// Сервіси кидають підкласи нижче, а глобальний обробник помилок у API перетворює їх на відповідь { error: "..." }.
public abstract class AppException : Exception
{
    public int StatusCode { get; }

    protected AppException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

// 400 — некоректні дані від користувача.
public class BadRequestException(string message) : AppException(400, message);

// 401 — не вдалося підтвердити, хто це (невірний логін/пароль).
public class UnauthorizedException(string message) : AppException(401, message);

// 403 — користувач відомий, але цю дію йому виконувати не можна.
public class ForbiddenException(string message) : AppException(403, message);

// 404 — запис не знайдено (або він належить іншому бізнесу — для користувача це те саме).
public class NotFoundException(string message) : AppException(404, message);

// 409 — дія конфліктує з поточним станом даних (наприклад, змінити вже доставлене замовлення).
public class ConflictException(string message) : AppException(409, message);
