namespace RouteUa.Application.Exceptions;

// Базовий виняток застосунку: містить HTTP-код і текст для користувача (українською).
// Лише для неочікуваного: запису немає або він чужий, немає входу чи прав. Відмови бізнес-правил
// («не вміститься», «уже доставлено», «логін зайнятий») — не винятки, а Result / Refusal (Application/Common).
// Глобальний обробник помилок у API перетворює винятки на відповідь { error: "..." }.
public abstract class AppException : Exception
{
    public int StatusCode { get; }

    protected AppException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}

// 401 — не вдалося підтвердити, хто це (невірний логін/пароль).
public class UnauthorizedException(string message) : AppException(401, message);

// 403 — користувач відомий, але цю дію йому виконувати не можна.
public class ForbiddenException(string message) : AppException(403, message);

// 404 — запис не знайдено (або він належить іншому бізнесу — для користувача це те саме).
public class NotFoundException(string message) : AppException(404, message);
