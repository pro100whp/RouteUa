using RouteUa.Application.Common;

namespace RouteUa.Tests.TestHelpers;

// Короткі перевірки Result у тестах: «дія вдалася» і «бізнес-правило відмовило».
public static class ResultExtensions
{
    // Дія має бути успішною — повертає її значення (інакше тест падає з текстом відмови).
    public static async Task<T> Ok<T>(this Task<Result<T>> task)
    {
        var result = await task;
        Assert.True(result.Refusal == null, result.Refusal?.Message);
        return result.Value!;
    }

    // Дія має бути відхилена з цим кодом (400 / 409) — повертає відмову, щоб перевірити текст.
    public static async Task<Refusal> Refused<T>(this Task<Result<T>> task, int statusCode) => Check((await task).Refusal, statusCode);

    public static async Task<Refusal> Refused(this Task<Refusal?> task, int statusCode) => Check(await task, statusCode);

    private static Refusal Check(Refusal? refusal, int statusCode)
    {
        Assert.NotNull(refusal);
        Assert.Equal(statusCode, refusal.StatusCode);
        return refusal;
    }
}
