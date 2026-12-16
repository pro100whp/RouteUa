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

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = BuildConnectionString(configuration);

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        services.AddSingleton(JwtSettings.FromConfiguration(configuration));
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Свій User-Agent — вимога Nominatim; таймаут, щоб не чекати вічно.
        services.AddHttpClient<IGeocoder, NominatimGeocoder>(client =>
        {
            client.BaseAddress = new Uri(configuration["Geocoding:NominatimUrl"] ?? "https://nominatim.openstreetmap.org/");
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RouteUA/1.0 (route planner, coursework)");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk");
        });

        // Таймаут 5 с: якщо OSRM не відповів — алгоритм бере відстані по прямій.
        services.AddMemoryCache();
        services.AddHttpClient<IDistanceProvider, OsrmDistanceProvider>(client =>
        {
            var baseUrl = configuration["OSRM_BASE_URL"] ?? configuration["Routing:OsrmUrl"] ?? "https://router.project-osrm.org/";
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RouteUA/1.0 (route planner, coursework)");
        });

        services.AddHttpClient<ITelegramReader, TelegramWebReader>(client =>
        {
            client.BaseAddress = new Uri("https://t.me/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; RouteUA/1.0; route planner, coursework)");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("uk");
        });

        services.AddHttpClient<IAiClient, GroqAiClient>(client =>
        {
            var baseUrl = configuration["GROQ_BASE_URL"] ?? "https://api.groq.com/openai/v1/";
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Таймаут більший за long polling (25 с).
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

        AddOutageProvider(services, configuration);

        services.AddSingleton<IOrderImportFileReader, OrderImportFileReader>();
        services.AddSingleton<IOrderImportTemplateBuilder, OrderImportTemplateBuilder>();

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

    // Пароль БД — у змінній SQL_SA_PASSWORD (.env), щоб секрет не потрапив у git.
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
