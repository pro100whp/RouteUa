namespace RouteUa.Application.Interfaces;

public interface IAiClient
{
    bool IsConfigured { get; }

    Task<string> Complete(string systemPrompt, string userMessage, CancellationToken cancellationToken);
}

public class AiUnavailableException(string message) : Exception(message);
