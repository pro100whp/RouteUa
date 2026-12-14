namespace RouteUa.Application.Common;

// Відмова бізнес-правила: очікувана ситуація («не вміститься», «немає світла», «уже доставлено»), а не аварія.
// Тому це звичайне значення, яке повертає сервіс, а не виняток. StatusCode — 400 (неправильні дані) або 409 (конфлікт зі станом),
// а для входу — 401 / 403. Винятки лишились для неочікуваного: запису вже немає (404), немає прав, збій БД.
// Дія без результату (видалення) повертає Refusal? — null означає «виконано».
// Details — кожна причина окремо; CanForce — диспетчер може підтвердити «Все одно зробити».
// Alternative — що ще можна зробити (наприклад, нести пішки без ліфта).
public record Refusal(int StatusCode, string Message, IReadOnlyList<string>? Details = null, bool CanForce = false, string? Alternative = null)
{
    public static Refusal BadRequest(string message) => new(400, message);
    public static Refusal Conflict(string message) => new(409, message);
}

// Результат дії: або значення, або відмова. Контролер віддає значення як є, а відмову — як { error, details, … }
// з кодом 400/409 (це робить RefusalFilter в API).
public interface IServiceResult
{
    Refusal? Refusal { get; }
    object? BoxedValue { get; }
}

public class Result<T> : IServiceResult
{
    private Result(T? value, Refusal? refusal) => (Value, Refusal) = (value, refusal);

    public T? Value { get; }
    public Refusal? Refusal { get; }
    public object? BoxedValue => Value;

    // Щоб у сервісах писати просто «return dto;» або «return Refusal.Conflict("…");».
    public static implicit operator Result<T>(T value) => new(value, null);
    public static implicit operator Result<T>(Refusal refusal) => new(default, refusal);
}
