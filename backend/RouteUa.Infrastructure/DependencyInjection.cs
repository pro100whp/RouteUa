using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Outages;
using RouteUa.Infrastructure.Import;
using RouteUa.Infrastructure.Integrations;
using RouteUa.Infrastructure.Persistence;
using RouteUa.Infrastructure.Reports;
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
        services.AddMemoryCache();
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

        // Telegram-бот для сповіщень клієнтам (TELEGRAM_BOT_TOKEN з .env). Таймаут більший за long polling (25 с).
        // Без токена — демо-відправник: повідомлення лише пишуться в лог і журнал сповіщень.
        services.AddHttpClient<ITelegramBot, TelegramBotClient>(client =>
        {
            client.BaseAddress = new Uri("https://api.telegram.org/");
            client.Timeout = TimeSpan.FromSeconds(40);
        });
        if (string.IsNullOrWhiteSpace(configuration["TELEGRAM_BOT_TOKEN"]))
            services.AddSingleton<INotificationSender, DemoNotificationSender>();
        else
            services.AddScoped<INotificationSender, TelegramNotificationSender>();
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();

        // Графіки відключень: OUTAGE_PROVIDER з .env — Yasno | Dtek | Manual | Demo (за замовчуванням Yasno).
        AddOutageProvider(services, configuration);

        // Імпорт замовлень з файлів.
        services.AddSingleton<IOrderImportFileReader, OrderImportFileReader>();
        services.AddSingleton<IOrderImportTemplateBuilder, OrderImportTemplateBuilder>();

        // Звіти: експорт у Excel (ClosedXML) і PDF (QuestPDF), маршрутний лист з QR-кодами.
        services.AddSingleton<IReportExporter, ReportExporter>();
        services.AddSingleton<IRouteSheetPdf, RouteSheetPdf>();

        return services;
    }

    private static void AddOutageProvider(IServiceCollection services, IConfiguration configuration)
    {
        var name = configuration["OUTAGE_PROVIDER"];
        switch ((string.IsNullOrWhiteSpace(name) ? "Yasno" : name).Trim().ToLowerInvariant())
        {
            case "yasno":
                // YASNO + запасний файл outage-data-ua (адреси — OUTAGE_DATA_UA_URLS через кому). Таймаут 20 с.
                var urls = configuration["OUTAGE_DATA_UA_URLS"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                services.AddSingleton(new YasnoOptions(urls is { Length: > 0 } ? urls : YasnoOptions.DefaultOutageDataUaUrls));
                services.AddSingleton<OutageFeedCache>();
                services.AddHttpClient<IOutageProvider, YasnoOutageProvider>(client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(20);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("RouteUA/1.0 (route planner, coursework)");
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                });
                break;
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
                throw new InvalidOperationException($"Невідомий OUTAGE_PROVIDER «{name}» у .env — допустимі значення: Yasno, Dtek, Manual, Demo.");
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
