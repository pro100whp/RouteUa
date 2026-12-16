namespace RouteUa.Application.Common;

// Відмова бізнес-правила — очікувана ситуація («не вміститься», «немає світла»), тому це значення, а не виняток.
public record Refusal(int StatusCode, string Message, IReadOnlyList<string>? Details = null, bool CanForce = false, string? Alternative = null)
{
    public static Refusal BadRequest(string message) => new(400, message);
    public static Refusal Conflict(string message) => new(409, message);
}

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

    public static implicit operator Result<T>(T value) => new(value, null);
    public static implicit operator Result<T>(Refusal refusal) => new(default, refusal);
}
