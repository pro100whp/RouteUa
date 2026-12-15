using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Api.Background;
using RouteUa.Api.Middleware;
using RouteUa.Api.Security;
using RouteUa.Api.Setup;
using RouteUa.Application.Common;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Application.Services.Import;
using RouteUa.Application.Services.Outages;
using RouteUa.Application.Services.Planning;
using RouteUa.Application.Services.RoadEvents;
using RouteUa.Application.Services.Reports;
using RouteUa.Application.Services.Notifications;
using RouteUa.Application.Services.Orders;
using RouteUa.Application.Services.RecurringOrders;
using RouteUa.Application.Services.Tracking;
using RouteUa.Infrastructure;

// Секрети (пароль БД, JWT_SECRET) беремо з файлу .env у корені репозиторію: шукаємо його вгору від папки запуску.
// NoClobber — якщо змінна вже задана в оточенні (наприклад, у Docker), .env її не перезаписує.
DotNetEnv.Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Назва CORS-політики, через яку фронтенд (Vite) може звертатися до API з іншого порту.
const string FrontendCorsPolicy = "Frontend";

builder.Services
    .AddControllers(options =>
    {
        // За замовчуванням кожен ендпоінт вимагає входу; публічні позначені [AllowAnonymous].
        var requireLogin = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(requireLogin));
        options.Filters.Add<RefusalFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Помилки валідації DTO (атрибути [Required] тощо) — у нашому форматі { error, details }.
        options.InvalidModelStateResponseFactory = ValidationErrorFormatter.CreateResponse;
    });

builder.Services.AddSwaggerWithJwt();
builder.Services.AddJwtAuthentication(builder.Configuration);

// Хто виконує запит — з JWT поточного HTTP-запиту.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// БД та інші реалізації з Infrastructure.
builder.Services.AddInfrastructure(builder.Configuration);

// Сервіси бізнес-логіки (Application).
builder.Services.AddScoped<DatabaseHealthService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<LookupService>();
builder.Services.AddScoped<CourierService>();
builder.Services.AddScoped<VehicleService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<AddressService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<OrderImportService>();
builder.Services.AddScoped<BusinessSettingsService>();

// Дорожні події і Telegram: модерація, канали, конвеєр «пост → ШІ → подія» і його фонове читання.
builder.Services.AddScoped<RoadEventService>();
builder.Services.AddScoped<TelegramChannelService>();
builder.Services.AddScoped<TelegramIngestService>();
builder.Services.AddHostedService<TelegramPollingService>();

// Графіки відключень світла (провайдер — OUTAGE_PROVIDER, див. Infrastructure).
builder.Services.AddScoped<OutageScheduleService>();
builder.Services.AddHostedService<OutageRefreshService>();

// Планування маршрутів: завантаження даних, побудова/відправлення плану, ручні правки, читання для сторінки.
builder.Services.AddScoped<PlanningDataLoader>();
builder.Services.AddScoped<PlanningQueryService>();
builder.Services.AddScoped<PlanningService>();
builder.Services.AddScoped<PlanWorkspaceLoader>();
builder.Services.AddScoped<PlanSaver>();
builder.Services.AddScoped<PlanEditService>();
builder.Services.AddScoped<PlanOptionsService>();
builder.Services.AddScoped<CourierShiftService>();
builder.Services.AddScoped<ReplanService>();
builder.Services.AddScoped<CourierDropService>();
builder.Services.AddScoped<DemoDayResetService>();

// Демо-режим: запуск для розробки або DEMO_MODE=true у .env — кнопки швидкого входу, «Скинути день (демо)».
builder.Services.AddSingleton(new DemoMode(
    builder.Environment.IsDevelopment() || string.Equals(builder.Configuration["DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase)));

// Застосунок кур'єра: маршрут на сьогодні, статуси зупинок і виплата, нотатки до адрес, позиція.
builder.Services.AddScoped<CourierRouteService>();
builder.Services.AddScoped<CourierStopService>();
builder.Services.AddScoped<CourierActivityService>();

// Повторні спроби невдалих доставок, регулярні замовлення (щоранку — фоновий сервіс), сторінка замовлення для клієнта.
builder.Services.AddScoped<OrderRetryService>();
builder.Services.AddScoped<RecurringOrderGenerator>();
builder.Services.AddScoped<RecurringOrderService>();
builder.Services.AddHostedService<RecurringOrdersService>();
builder.Services.AddScoped<TrackingService>();

// Сповіщення клієнтам (Telegram-бот або Demo): тексти й журнал, прив'язка клієнта до бота, фонове читання /start.
// PUBLIC_APP_URL — адреса фронтенду для посилань /t/{токен} у повідомленнях.
builder.Services.AddSingleton(new AppLinks(builder.Configuration["PUBLIC_APP_URL"] ?? "http://localhost:5173"));
builder.Services.AddScoped<CustomerNotifier>();
builder.Services.AddScoped<NotificationLogService>();
builder.Services.AddScoped<TelegramLinkService>();
builder.Services.AddScoped<TelegramBotUpdateHandler>();
builder.Services.AddScoped<DemoTelegramChat>();   // демо-клієнт ← DEMO_TELEGRAM_CHAT_ID (див. README)
builder.Services.AddHostedService<TelegramBotService>();

// Звіти, виплати, експорт у Excel / PDF, маршрутний лист.
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ReportExportService>();
builder.Services.AddScoped<RouteSheetService>();

// Дозволені адреси фронтенду беремо з appsettings.json (секція "Cors:AllowedOrigins").
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Content-Disposition")); // щоб фронт бачив ім'я файлу при завантаженні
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
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
