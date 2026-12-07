using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Integrations;

// Groq — OpenAI-сумісний чат (POST chat/completions). Ключ GROQ_API_KEY і модель GROQ_MODEL — лише з .env,
// у git не потрапляють. Без ключа IsConfigured = false і запитів немає. Таймаут — при реєстрації HttpClient.
public class GroqAiClient(HttpClient httpClient, IConfiguration configuration) : IAiClient
{
    public const string DefaultModel = "llama-3.3-70b-versatile";

    private string? ApiKey => string.IsNullOrWhiteSpace(configuration["GROQ_API_KEY"]) ? null : configuration["GROQ_API_KEY"]!.Trim();

    public bool IsConfigured => ApiKey != null;

    public async Task<string> Complete(string systemPrompt, string userMessage, CancellationToken cancellationToken)
    {
        if (ApiKey is not { } key) throw new AiUnavailableException("ШІ не налаштовано: немає GROQ_API_KEY у .env");

        var request = new ChatRequest(
            configuration["GROQ_MODEL"] is { Length: > 0 } model ? model : DefaultModel,
            [new ChatMessage("system", systemPrompt), new ChatMessage("user", userMessage)],
            Temperature: 0,
            new ResponseFormat("json_object"));   // режим JSON: модель зобов'язана повернути валідний JSON

        using var message = new HttpRequestMessage(HttpMethod.Post, "chat/completions") { Content = JsonContent.Create(request) };
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
        try
        {
            using var response = await httpClient.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Groq відхилив ключ (401) — перевірте GROQ_API_KEY",
                    HttpStatusCode.TooManyRequests => "перевищено ліміт запитів Groq (429) — спробуємо пізніше",
                    _ => $"Groq повернув помилку {(int)response.StatusCode}",
                });
            var body = await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken);
            return body?.Choices.FirstOrDefault()?.Message.Content ?? throw new AiUnavailableException("Groq повернув порожню відповідь");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiUnavailableException($"Groq не відповів за {httpClient.Timeout.TotalSeconds:0} с");
        }
        catch (HttpRequestException exception)
        {
            throw new AiUnavailableException($"немає зв'язку з Groq ({exception.Message})");
        }
        catch (JsonException)
        {
            throw new AiUnavailableException("Groq повернув відповідь у невідомому форматі");
        }
    }

    private record ChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<ChatMessage> Messages,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("response_format")] ResponseFormat ResponseFormat);

    private record ChatMessage([property: JsonPropertyName("role")] string Role, [property: JsonPropertyName("content")] string Content);

    private record ResponseFormat([property: JsonPropertyName("type")] string Type);

    private class ChatResponse
    {
        [JsonPropertyName("choices")] public List<Choice> Choices { get; set; } = [];
    }

    private class Choice
    {
        [JsonPropertyName("message")] public ChatMessage Message { get; set; } = new("assistant", "");
    }
}
