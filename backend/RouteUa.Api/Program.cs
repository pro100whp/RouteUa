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

// NoClobber: змінна з оточення (наприклад, Docker) має пріоритет над .env.
DotNetEnv.Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

const string FrontendCorsPolicy = "Frontend";

builder.Services
    .AddControllers(options =>
    {
        var requireLogin = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(requireLogin));
        options.Filters.Add<RefusalFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ValidationErrorFormatter.CreateResponse;
    });

builder.Services.AddSwaggerWithJwt();
builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddInfrastructure(builder.Configuration);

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

builder.Services.AddScoped<RoadEventService>();
builder.Services.AddScoped<TelegramChannelService>();
builder.Services.AddScoped<TelegramIngestService>();
builder.Services.AddHostedService<TelegramPollingService>();

builder.Services.AddScoped<OutageScheduleService>();
builder.Services.AddHostedService<OutageRefreshService>();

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

builder.Services.AddSingleton(new DemoMode(
    builder.Environment.IsDevelopment() || string.Equals(builder.Configuration["DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase)));

builder.Services.AddScoped<CourierRouteService>();
builder.Services.AddScoped<CourierStopService>();
builder.Services.AddScoped<CourierActivityService>();

builder.Services.AddScoped<OrderRetryService>();
builder.Services.AddScoped<RecurringOrderGenerator>();
builder.Services.AddScoped<RecurringOrderService>();
builder.Services.AddHostedService<RecurringOrdersService>();
builder.Services.AddScoped<TrackingService>();

builder.Services.AddSingleton(new AppLinks(builder.Configuration["PUBLIC_APP_URL"] ?? "http://localhost:5173"));
builder.Services.AddScoped<CustomerNotifier>();
builder.Services.AddScoped<NotificationLogService>();
builder.Services.AddScoped<TelegramLinkService>();
builder.Services.AddScoped<TelegramBotUpdateHandler>();
builder.Services.AddScoped<DemoTelegramChat>();
builder.Services.AddHostedService<TelegramBotService>();

builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ReportExportService>();
builder.Services.AddScoped<RouteSheetService>();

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
