using Microsoft.Data.SqlClient;

namespace RouteUa.Api.Middleware;

// Перекладає технічні помилки SQL Server на зрозумілі українські повідомлення
// (щоб у інтерфейсі не з'являлось «The DELETE statement conflicted with the REFERENCE constraint...»).
public static class DatabaseErrorTranslator
{
    // Коди помилок SQL Server.
    private const int ConstraintViolation = 547;   // FK або CHECK
    private const int UniqueIndexViolation = 2601; // дубль в унікальному індексі
    private const int UniqueConstraintViolation = 2627; // дубль в UNIQUE-обмеженні

    // Назва UNIQUE-обмеження/індексу (зі schema.sql) → що саме повторюється.
    private static readonly Dictionary<string, string> UniqueMessages = new()
    {
        ["UQ__Users"] = "Такий логін уже зайнятий.",
        ["UX_Couriers_UserId"] = "Цей обліковий запис уже прив'язаний до іншого кур'єра.",
        ["UQ_Products_Business_Name"] = "Товар з такою назвою вже є.",
        ["UQ_Customers_Business_Phone"] = "Клієнт з таким телефоном уже є.",
        ["UQ_Addresses"] = "Такий будинок уже є в довіднику адрес.",
        ["UQ_CustomerAddresses"] = "Ця адреса (з такою квартирою) вже додана клієнту.",
        ["UQ_OrderItems"] = "Один товар двічі в замовленні — об'єднайте рядки.",
    };

    // Повертає (HTTP-код, текст) або null, якщо це не та помилка БД, яку ми вміємо пояснити.
    public static (int StatusCode, string Message)? Translate(SqlException exception)
    {
        switch (exception.Number)
        {
            case UniqueIndexViolation:
            case UniqueConstraintViolation:
                return (StatusCodes.Status409Conflict, TranslateUnique(exception.Message));

            case ConstraintViolation when exception.Message.Contains("CHECK constraint"):
                return (StatusCodes.Status400BadRequest, "Дані не пройшли перевірку (наприклад, кількість має бути більшою за 0, а вікно «з» — раніше за «до»).");

            case ConstraintViolation when exception.Message.Contains("DELETE statement"):
                return (StatusCodes.Status409Conflict, "Неможливо видалити: запис використовується в інших даних (замовленнях, маршрутах тощо). Деактивуйте його замість видалення.");

            case ConstraintViolation:
                return (StatusCodes.Status400BadRequest, "Пов'язаний запис не знайдено. Оновіть сторінку й виберіть значення ще раз.");

            default:
                return null;
        }
    }

    private static string TranslateUnique(string sqlMessage)
    {
        foreach (var (constraintName, message) in UniqueMessages)
        {
            if (sqlMessage.Contains(constraintName))
            {
                return message;
            }
        }
        return "Такий запис уже існує.";
    }
}
