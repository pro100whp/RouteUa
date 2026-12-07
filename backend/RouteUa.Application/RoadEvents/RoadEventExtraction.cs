using System.Globalization;
using System.Text.Json;
using RouteUa.Domain.Constants;

namespace RouteUa.Application.RoadEvents;

// Подія, яку ШІ витягнув з поста (вже перевірена за схемою розділу 5.6).
// UntilLocal — київський час «до», якщо в пості сказано.
public record ExtractedRoadEvent(
    string TypeCode, string Location, string? Direction, string Severity, DateTime? UntilLocal, string? Advice, decimal Confidence);

// Результат розбору відповіді ШІ: Error != null — відповідь не за схемою; Event == null і Error == null — пост не про рух.
public record ExtractionResult(ExtractedRoadEvent? Event, string? Error)
{
    public bool IsRelevant => Event != null;
}

// Промпт для ШІ і перевірка його відповіді — чисті функції, без мережі.
public static class RoadEventExtraction
{
    public static readonly string[] TypeCodes = ["closure", "accident", "jam", "repair", "damage"];

    public const string SystemPrompt = """
        Ти аналізуєш пости з Telegram-каналів про ситуацію на дорогах Києва для сервісу планування маршрутів доставки.
        Визнач, чи описує пост дорожню подію в Києві, яка заважає руху АВТОМОБІЛІВ: перекриття, ДТП, затор, ремонт дороги, пошкодження дороги.
        Не є подією: зміни маршрутів чи затримки громадського транспорту без обмеження руху авто, новини не про дороги, події не в Києві.
        Відповідай ЛИШЕ JSON без пояснень. Якщо події немає: {"relevant": false}
        Якщо є:
        {"relevant": true, "type": "closure|accident|jam|repair|damage", "location": "міст Патона",
         "direction": "на лівий берег" або null, "severity": "low|medium|high", "until": "2026-12-10T18:00" або null,
         "advice": "об'їзд через Дарницький міст" або null, "confidence": 0.0-1.0}
        Правила: location — коротка назва об'єкта українською (міст — «міст Патона», «Північний міст»; вулиця — «вулиця Хрещатик»);
        severity: high — проїзду немає (перекрито), medium — рух ускладнено/обмежено, low — невеликі затримки;
        until — київський час завершення, лише якщо він явно вказаний у пості; confidence — наскільки ти впевнений.
        """;

    // Текст для ШІ: дата поста допомагає перетворити «до 18:00» на повну дату.
    public static string UserMessage(string postText, DateTime postedAtKyiv) =>
        $"Дата і час поста (Київ): {postedAtKyiv:yyyy-MM-dd HH:mm}\nТекст поста:\n{postText}";

    public static ExtractionResult Parse(string? reply)
    {
        if (string.IsNullOrWhiteSpace(reply)) return Fail("порожня відповідь");
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(StripCodeFence(reply));
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Fail("не JSON");
        }
        if (root.ValueKind != JsonValueKind.Object) return Fail("очікувався JSON-об'єкт");
        if (!root.TryGetProperty("relevant", out var relevant) || relevant.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return Fail("немає поля relevant (true/false)");
        if (relevant.ValueKind == JsonValueKind.False) return new ExtractionResult(null, null);

        var type = Text(root, "type")?.ToLowerInvariant();
        if (type == null || !TypeCodes.Contains(type)) return Fail($"невідомий type «{type}»");

        var location = Text(root, "location");
        if (location == null) return Fail("немає location");

        var severity = Text(root, "severity")?.ToLowerInvariant() switch
        {
            "low" => RoadEventSeverities.Low,
            "medium" => RoadEventSeverities.Medium,
            "high" => RoadEventSeverities.High,
            _ => null,
        };
        if (severity == null) return Fail("severity має бути low, medium або high");

        if (!root.TryGetProperty("confidence", out var confidenceElement) || !confidenceElement.TryGetDecimal(out var confidence)
            || confidence is < 0 or > 1)
            return Fail("confidence має бути числом від 0 до 1");

        DateTime? until = null;
        if (Text(root, "until") is { } untilText)
        {
            if (!DateTime.TryParse(untilText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return Fail($"until «{untilText}» — не дата");
            until = DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
        }

        return new ExtractionResult(new ExtractedRoadEvent(type, Cut(location, 300)!, Cut(Text(root, "direction"), 100), severity, until,
            Cut(Text(root, "advice"), 300), Math.Round(confidence, 2)), null);
    }

    private static ExtractionResult Fail(string error) => new(null, error);

    // Рядкове поле або null (якщо поля немає, воно null чи порожнє).
    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    // Обрізає задовгий текст під розмір поля в БД (null лишається null).
    private static string? Cut(string? text, int max) => text == null || text.Length <= max ? text : text[..max];

    // Моделі іноді загортають JSON у ```json … ``` — прибираємо обгортку.
    private static string StripCodeFence(string reply)
    {
        var text = reply.Trim();
        if (!text.StartsWith("```")) return text;
        var start = text.IndexOf('\n');
        var end = text.LastIndexOf("```", StringComparison.Ordinal);
        return start > 0 && end > start ? text[(start + 1)..end] : text.Trim('`');
    }
}
