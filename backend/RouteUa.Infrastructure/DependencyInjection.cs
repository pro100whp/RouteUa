using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Outages;
using RouteUa.Infrastructure.Import;
using RouteUa.Infrastructure.Integrations;
using RouteUa.Infrastructure.Persistence;
using RouteUa.Infrastructure.Security;

namespace RouteUa.Infrastructure;

// Реєстрація всього, що реалізує Infrastructure (БД, безпека, геокодування, відстані, імпорт), у DI-контейнері API.
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = BuildConnectionString(configuration);

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

        // Сервіси Application просять IAppDbContext — віддаємо їм той самий AppDbContext на запит.
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        // Безпека: хешування паролів і видача JWT.
        services.AddSingleton(JwtSettings.FromConfiguration(configuration));
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Геокодування адрес через Nominatim: свій User-Agent (вимога сервісу) і таймаут, щоб не чекати вічно.
        services.AddHttpClient<IGeocoder, NominatimGeocoder>(client =>
        {
            client.BaseAddress = new Uri(configuration["Geocoding:NominatimUrl"] ?? "https://nominatim.openstreetmap.org/");
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RouteUA/1.0 (route planner, coursework)");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk");
        });

        // Відстані дорогами (OSRM). Адреса — OSRM_BASE_URL з .env або Routing:OsrmUrl з appsettings.
        // Таймаут 5 с: якщо сервер не відповів — алгоритм бере відстані по прямій.
        services.AddHttpClient<IDistanceProvider, OsrmDistanceProvider>(client =>
        {
            var baseUrl = configuration["OSRM_BASE_URL"] ?? configuration["Routing:OsrmUrl"] ?? "https://router.project-osrm.org/";
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RouteUA/1.0 (route planner, coursework)");
        });

        // Telegram: веб-версія публічних каналів (https://t.me/s/<канал>).
        services.AddHttpClient<ITelegramReader, TelegramWebReader>(client =>
        {
            client.BaseAddress = new Uri("https://t.me/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; RouteUA/1.0; route planner, coursework)");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk");
        });

        // ШІ: Groq (OpenAI-сумісний API). Ключ і модель — GROQ_API_KEY / GROQ_MODEL з .env. Таймаут 30 с.
        services.AddHttpClient<IAiClient, GroqAiClient>(client =>
        {
            var baseUrl = configuration["GROQ_BASE_URL"] ?? "https://api.groq.com/openai/v1/";
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Графіки відключень: OUTAGE_PROVIDER з .env — Dtek | Manual | Demo (за замовчуванням Demo).
        AddOutageProvider(services, configuration["OUTAGE_PROVIDER"]);

        // Імпорт замовлень з файлів.
        services.AddSingleton<IOrderImportFileReader, OrderImportFileReader>();
        services.AddSingleton<IOrderImportTemplateBuilder, OrderImportTemplateBuilder>();

        return services;
    }

    private static void AddOutageProvider(IServiceCollection services, string? name)
    {
        switch ((name ?? "Demo").Trim().ToLowerInvariant())
        {
            case "dtek":
                // Портал ДТЕК: cookie сесії потрібні для CSRF-токена; таймаут 20 с.
                services.AddHttpClient<IOutageProvider, DtekKyivOutageProvider>(client =>
                {
                    client.BaseAddress = new Uri("https://www.dtek-kem.com.ua/");
                    client.Timeout = TimeSpan.FromSeconds(20);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; RouteUA/1.0; route planner, coursework)");
                    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk");
                }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = true, CookieContainer = new System.Net.CookieContainer() });
                break;
            case "manual":
                services.AddSingleton<IOutageProvider, ManualOutageProvider>();
                break;
            case "demo":
                services.AddSingleton<IOutageProvider, DemoOutageProvider>();
                break;
            default:
                throw new InvalidOperationException($"Невідомий OUTAGE_PROVIDER «{name}» у .env — допустимі значення: Dtek, Manual, Demo.");
        }
    }

    // Рядок з'єднання без пароля лежить в appsettings.json ("ConnectionStrings:RouteUa"),
    // а пароль — у змінній SQL_SA_PASSWORD (файл .env), щоб секрет не потрапив у git.
    private static string BuildConnectionString(IConfiguration configuration)
    {
        var baseConnectionString = configuration.GetConnectionString("RouteUa")
            ?? throw new InvalidOperationException("У налаштуваннях немає рядка з'єднання ConnectionStrings:RouteUa.");

        var password = configuration["SQL_SA_PASSWORD"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Не задано пароль до БД: додайте SQL_SA_PASSWORD у файл .env у корені репозиторію.");
        }

        var builder = new SqlConnectionStringBuilder(baseConnectionString) { Password = password };
        return builder.ConnectionString;
    }
}
