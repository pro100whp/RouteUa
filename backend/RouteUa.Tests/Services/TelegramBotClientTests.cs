using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RouteUa.Application.Interfaces;
using RouteUa.Infrastructure.Integrations;

namespace RouteUa.Tests.Services;

// Токен від @BotFather має вигляд «<id>:<ключ>». Без скісної риски на початку шляху
// «bot123:...» розбирається як абсолютний URI зі схемою «bot123» і запит не йде на api.telegram.org.
public class TelegramBotClientTests
{
    private const string Token = "123456789:AAH-test_Token";

    [Fact]
    public async Task SendMessage_TokenWithColon_PostsToTelegramApi()
    {
        var http = new RecordingHttp("""{"ok":true,"result":{}}""");

        var sent = await Client(http).SendMessage(42, "Привіт", CancellationToken.None);

        Assert.True(sent);
        Assert.Equal([$"https://api.telegram.org/bot{Token}/sendMessage"], http.Requests);
    }

    [Fact]
    public async Task GetUpdates_TokenWithColon_PostsToTelegramApi()
    {
        var http = new RecordingHttp("""{"ok":true,"result":[{"update_id":7,"message":{"chat":{"id":42},"text":"/start"}}]}""");

        var updates = await Client(http).GetUpdates(0, CancellationToken.None);

        Assert.Equal([new TelegramBotMessage(7, 42, "/start")], updates);
        Assert.Equal([$"https://api.telegram.org/bot{Token}/getUpdates"], http.Requests);
    }

    private static TelegramBotClient Client(RecordingHttp handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["TELEGRAM_BOT_TOKEN"] = Token })
            .Build();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://api.telegram.org/") };
        return new TelegramBotClient(httpClient, configuration, NullLogger<TelegramBotClient>.Instance);
    }

    private class RecordingHttp(string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
