using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using RouteUa.Api.Middleware;
using RouteUa.Infrastructure.Security;

namespace RouteUa.Api.Setup;

// Налаштування перевірки JWT-токена у вхідних запитах (заголовок Authorization: Bearer <токен>).
public static class AuthSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = JwtSettings.FromConfiguration(configuration);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Не перейменовувати claims на довгі Microsoft-URI: залишаємо "role", "userId" як у токені.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = settings.SigningKey,
                    RoleClaimType = JwtSettings.RoleClaim,
                    NameClaimType = JwtSettings.LoginClaim,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
                // Замість порожніх 401/403 — зрозумілий текст у форматі { error: "..." }.
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await ErrorResponse.Write(context.Response, StatusCodes.Status401Unauthorized,
                            "Потрібно увійти в систему (або сесія закінчилась).");
                    },
                    OnForbidden = context => ErrorResponse.Write(context.Response, StatusCodes.Status403Forbidden,
                        "Недостатньо прав для цієї дії."),
                };
            });

        services.AddAuthorization();
        return services;
    }
}
