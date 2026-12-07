using System.Globalization;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Integrations;

// Читання публічного каналу через веб-версію https://t.me/s/<канал> — звичайний HTML, без акаунта і Bot API.
// Таймаут і User-Agent задаються при реєстрації HttpClient (DependencyInjection).
public class TelegramWebReader(HttpClient httpClient) : ITelegramReader
{
    public async Task<IReadOnlyList<TelegramMessage>> ReadLatest(string channelUsername, CancellationToken cancellationToken)
    {
        string html;
        try
        {
            using var response = await httpClient.GetAsync($"s/{Uri.EscapeDataString(channelUsername)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new TelegramReadException($"t.me відповів {(int)response.StatusCode} — канал недоступний");
            // Неіснуючий канал t.me перенаправляє на головну — тоді на сторінці немає постів.
            if (response.RequestMessage?.RequestUri?.AbsolutePath.StartsWith("/s/", StringComparison.OrdinalIgnoreCase) == false)
                throw new TelegramReadException("канал не знайдено або він не публічний");
            html = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TelegramReadException("t.me не відповів вчасно");
        }
        catch (HttpRequestException exception)
        {
            throw new TelegramReadException($"немає зв'язку з t.me ({exception.Message})");
        }
        return TelegramHtmlParser.Parse(html);
    }
}

// Розбір HTML сторінки каналу. Окремо від мережі — щоб перевіряти тестами на збереженому HTML.
public static class TelegramHtmlParser
{
    public static List<TelegramMessage> Parse(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var result = new List<TelegramMessage>();
        foreach (var message in document.QuerySelectorAll("div.tgme_widget_message[data-post]"))
        {
            // data-post="kyivpasstrans/22880" → номер поста 22880
            var dataPost = message.GetAttribute("data-post") ?? "";
            if (!long.TryParse(dataPost[(dataPost.LastIndexOf('/') + 1)..], out var messageId)) continue;

            var textElement = message.QuerySelector(".tgme_widget_message_text");
            var text = textElement == null ? "" : ReadText(textElement);
            if (text.Length == 0) continue;   // фото чи відео без підпису — подію з нього не витягти

            var time = message.QuerySelector(".tgme_widget_message_date time[datetime]")?.GetAttribute("datetime");
            if (!DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out var postedAt)) continue;

            var url = message.QuerySelector("a.tgme_widget_message_date")?.GetAttribute("href") ?? $"https://t.me/{dataPost}";
            result.Add(new TelegramMessage(messageId, text, postedAt.UtcDateTime, url));
        }
        return result;
    }

    // Текст поста з переносами рядків (<br> → \n), без зайвих пробілів.
    private static string ReadText(IElement element)
    {
        foreach (var lineBreak in element.QuerySelectorAll("br").ToList())
            lineBreak.Replace(element.Owner!.CreateTextNode("\n"));
        var lines = element.TextContent.Split('\n').Select(line => line.Trim());
        return string.Join("\n", lines).Trim();
    }
}
