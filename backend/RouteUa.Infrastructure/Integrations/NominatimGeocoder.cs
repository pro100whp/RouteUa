using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Integrations;

// Геокодування через Nominatim (OpenStreetMap): адреса → координати (+ поверховість, якщо є в OSM).
// Правила публічного сервера: свій User-Agent і не більше 1 запиту на секунду.
// Таймаут і User-Agent задаються при реєстрації HttpClient (DependencyInjection).
public class NominatimGeocoder : IGeocoder
{
    private static readonly SemaphoreSlim OneRequestAtATime = new(1, 1);
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(1100);
    private static DateTime _lastRequestAt = DateTime.MinValue;

    private readonly HttpClient _httpClient;
    private readonly ILogger<NominatimGeocoder> _logger;

    public NominatimGeocoder(HttpClient httpClient, ILogger<NominatimGeocoder> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<GeocodeResult?> Geocode(string city, string street, string house, CancellationToken cancellationToken)
    {
        var query = $"search?format=jsonv2&limit=1&extratags=1&countrycodes=ua" +
                    $"&city={Uri.EscapeDataString(city)}&street={Uri.EscapeDataString($"{house} {street}")}";
        try
        {
            var places = await GetThrottled(query, cancellationToken);
            var place = places?.FirstOrDefault();
            return place == null ? null : ToResult(place);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Збій зовнішнього сервісу не повинен ламати систему: повертаємо «не знайдено», користувач введе координати вручну.
            _logger.LogWarning(exception, "Nominatim недоступний для адреси {Street}, {House}", street, house);
            return null;
        }
    }

    // Черга запитів: між двома запитами — щонайменше 1,1 с (вимога Nominatim).
    private async Task<List<NominatimPlace>?> GetThrottled(string query, CancellationToken cancellationToken)
    {
        await OneRequestAtATime.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastRequestAt + MinInterval - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, cancellationToken);
            _lastRequestAt = DateTime.UtcNow;

            using var response = await _httpClient.GetAsync(query, cancellationToken);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<List<NominatimPlace>>(json, cancellationToken: cancellationToken);
        }
        finally
        {
            OneRequestAtATime.Release();
        }
    }

    private static GeocodeResult ToResult(NominatimPlace place)
    {
        var latitude = decimal.Parse(place.Latitude, CultureInfo.InvariantCulture);
        var longitude = decimal.Parse(place.Longitude, CultureInfo.InvariantCulture);
        int? floors = null;
        if (place.ExtraTags != null && place.ExtraTags.TryGetValue("building:levels", out var levels)
            && int.TryParse(levels, out var parsedLevels) && parsedLevels is > 0 and <= 200)
        {
            floors = parsedLevels;
        }
        return new GeocodeResult(latitude, longitude, floors);
    }

    // Потрібні поля відповіді Nominatim (координати приходять рядками).
    private class NominatimPlace
    {
        [JsonPropertyName("lat")] public string Latitude { get; set; } = "";
        [JsonPropertyName("lon")] public string Longitude { get; set; } = "";
        [JsonPropertyName("extratags")] public Dictionary<string, string>? ExtraTags { get; set; }
    }
}
