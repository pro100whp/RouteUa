using RouteUa.Api.Middleware;
using RouteUa.Application.Services;
using RouteUa.Infrastructure;

// Секрети (пароль БД тощо) беремо з файлу .env у корені репозиторію: шукаємо його вгору від папки запуску.
// NoClobber — якщо змінна вже задана в оточенні (наприклад, у Docker), .env її не перезаписує.
DotNetEnv.Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Назва CORS-політики, через яку фронтенд (Vite) може звертатися до API з іншого порту.
const string FrontendCorsPolicy = "Frontend";

builder.Services.AddControllers();

// БД та інші реалізації з Infrastructure.
builder.Services.AddInfrastructure(builder.Configuration);

// Сервіси бізнес-логіки (Application).
builder.Services.AddScoped<DatabaseHealthService>();

// Swagger: опис API та сторінка для ручного тестування ендпоінтів.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Дозволені адреси фронтенду беремо з appsettings.json (секція "Cors:AllowedOrigins").
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Обробник помилок ставимо першим, щоб він перехоплював винятки з усіх наступних кроків.
app.UseMiddleware<ErrorHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(FrontendCorsPolicy);
app.UseAuthorization();
app.MapControllers();

app.Run();
