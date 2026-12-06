using RouteUa.Api.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Назва CORS-політики, через яку фронтенд (Vite) може звертатися до API з іншого порту.
const string FrontendCorsPolicy = "Frontend";

builder.Services.AddControllers();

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
