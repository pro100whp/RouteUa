namespace RouteUa.Application.Interfaces;

// Мовна модель (OpenAI-сумісний чат). Реалізація — GroqAiClient; ключ і модель — у .env (GROQ_API_KEY, GROQ_MODEL).
public interface IAiClient
{
    // false — ключа немає: виклики не робимо, пост позначаємо «ШІ не налаштовано».
    bool IsConfigured { get; }

    // Відповідь моделі текстом (просимо JSON). Таймаут, мережа, помилка сервісу → AiUnavailableException з текстом українською.
    Task<string> Complete(string systemPrompt, string userMessage, CancellationToken cancellationToken);
}

public class AiUnavailableException(string message) : Exception(message);
