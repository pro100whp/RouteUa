using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RouteUa.Application.Interfaces;
using RouteUa.Infrastructure.Persistence;
using RouteUa.Infrastructure.Security;

namespace RouteUa.Infrastructure;

// Реєстрація всього, що реалізує Infrastructure (поки лише БД), у DI-контейнері API.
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

        return services;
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
