using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;

namespace RouteUa.Infrastructure.Integrations;

// Відстані й час дорогами через OSRM (публічний сервер router.project-osrm.org або свій).
// /table — матриця «кожен з кожним», /route — лінія маршруту для карти.
// Таймаут 5 с (задається в DependencyInjection). Якщо OSRM недоступний — оцінка по прямій,
// щоб збій зовнішнього сервісу не ламав планування.
public class OsrmDistanceProvider : IDistanceProvider
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OsrmDistanceProvider> _logger;
    private readonly IMemoryCache _cache;   // ті самі точки — та сама відповідь: ручні правки плану перераховуються миттєво

    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(12);

    public OsrmDistanceProvider(HttpClient httpClient, ILogger<OsrmDistanceProvider> logger, IMemoryCache cache)
    {
        _httpClient = httpClient;
        _logger = logger;
        _cache = cache;
    }

    public async Task<TravelMatrix> GetMatrix(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        var fallback = StraightLineDistances.Build(points);
        if (points.Count < 2) return fallback;
        try
        {
            var table = await Get<OsrmTable>($"table/v1/driving/{Coordinates(points)}?annotations=duration,distance", cancellationToken);
            if (table?.Code != "Ok" || table.Durations == null || table.Distances == null) return fallback;
            return ToMatrix(table, fallback);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(exception, "OSRM недоступний — відстані по прямій ({Count} точок)", points.Count);
            return fallback;
        }
    }

    public async Task<List<GeoPoint>?> GetRouteLine(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken)
    {
        if (points.Count < 2) return null;
        try
        {
            var route = await Get<OsrmRoute>($"route/v1/driving/{Coordinates(points)}?overview=full&geometries=geojson", cancellationToken);
            var line = route?.Routes?.FirstOrDefault()?.Geometry?.Coordinates;
            // GeoJSON зберігає [довгота, широта]
            return line?.Select(c => new GeoPoint(c[1], c[0])).ToList();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(exception, "OSRM недоступний — лінія маршруту не побудована");
            return null;
        }
    }

    // Секунди → хвилини, метри → км. Порожня клітинка (OSRM не знайшов дороги) — береться оцінка по прямій.
    private static TravelMatrix ToMatrix(OsrmTable table, TravelMatrix fallback)
    {
        var n = fallback.Size;
        var km = new double[n, n];
        var minutes = new double[n, n];
        for (var i = 0; i < n; i++)
        for (var j = 0; j < n; j++)
        {
            km[i, j] = table.Distances![i][j] is { } meters ? meters / 1000 : fallback.Km[i, j];
            minutes[i, j] = table.Durations![i][j] is { } seconds ? seconds / 60 : fallback.Minutes[i, j];
        }
        return new TravelMatrix(km, minutes, isRoadData: true);
    }

    private async Task<T?> Get<T>(string url, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(url, out T? cached)) return cached;
        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var json = await response.Content.ReadAsStreamAsync(cancellationToken);
        var result = await JsonSerializer.DeserializeAsync<T>(json, cancellationToken: cancellationToken);
        if (result != null) _cache.Set(url, result, CacheTime);
        return result;
    }

    // OSRM приймає точки як «довгота,широта;довгота,широта;…»
    private static string Coordinates(IEnumerable<GeoPoint> points) =>
        string.Join(';', points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Longitude:0.######},{p.Latitude:0.######}")));

    private class OsrmTable
    {
        [JsonPropertyName("code")] public string? Code { get; set; }
        [JsonPropertyName("durations")] public List<List<double?>>? Durations { get; set; }
        [JsonPropertyName("distances")] public List<List<double?>>? Distances { get; set; }
    }

    private class OsrmRoute
    {
        [JsonPropertyName("routes")] public List<OsrmRouteItem>? Routes { get; set; }
    }

    private class OsrmRouteItem
    {
        [JsonPropertyName("geometry")] public OsrmGeometry? Geometry { get; set; }
    }

    private class OsrmGeometry
    {
        [JsonPropertyName("coordinates")] public List<double[]>? Coordinates { get; set; }
    }
}
