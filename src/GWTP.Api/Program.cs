using System.Text;
using Hangfire;
using Hangfire.PostgreSql;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;
using GWTP.Api.Features.Admin;
using GWTP.Api.Features.Auth;
using GWTP.Api.Features.NIN;
using GWTP.Api.Features.Onboarding;
using GWTP.Api.Features.Payments;
using GWTP.Api.Features.Receipts;
using GWTP.Api.Features.Reports;
using OfficeOpenXml;
using GWTP.Api.Infrastructure.Auth;
using GWTP.Api.Infrastructure.Identity;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Notifications;
using GWTP.Api.Infrastructure.Payments;
using GWTP.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ─── Logging ─────────────────────────────────────────────────────────────────
builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
       .Enrich.FromLogContext()
       .Enrich.WithProperty("Application", "GWTP")
       .Enrich.WithProperty("Environment", ctx.HostingEnvironment.EnvironmentName)
       .WriteTo.Console(outputTemplate:
           "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
       .WriteTo.File(
           path: "logs/gwtp-.log",
           rollingInterval: RollingInterval.Day,
           retainedFileCountLimit: 14,
           fileSizeLimitBytes: 100_000_000,
           outputTemplate:
               "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"));

// ─── Multi-tenancy ────────────────────────────────────────────────────────────
builder.Services.AddScoped<ITenantContext, TenantContext>();

// ─── Database ─────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ─── Auth — JWT Bearer only ───────────────────────────────────────────────────
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"]!))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OperatorPolicy", p => p.RequireRole("Operator"));
    options.AddPolicy("StateAdminPolicy", p => p.RequireRole("StateAdmin", "SuperAdmin"));
    options.AddPolicy("SuperAdminPolicy", p => p.RequireRole("SuperAdmin"));
});

// ─── Hangfire (PostgreSQL storage, same DB) ───────────────────────────────────
var hangfireConnection = builder.Configuration.GetConnectionString("DefaultConnection")!;
builder.Services.AddHangfire(cfg =>
    cfg.UsePostgreSqlStorage(opts => opts.UseNpgsqlConnection(hangfireConnection)));

builder.Services.AddHangfireServer(opts =>
{
    opts.WorkerCount = 20;
    opts.Queues = ["bulk-payments", "receipts", "notifications", "default"];
});

// ─── EPPlus license ───────────────────────────────────────────────────────────
ExcelPackage.License.SetNonCommercialOrganization("GWTP");

// ─── RabbitMQ via MassTransit ─────────────────────────────────────────────────
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<BulkChunkConsumer>();

    x.UsingRabbitMq((ctx, cfg) =>
    {
        var host = builder.Configuration["RabbitMQ:Host"]!;
        var username = builder.Configuration["RabbitMQ:Username"]!;
        var password = builder.Configuration["RabbitMQ:Password"]!;

        cfg.Host(host, "/", h =>
        {
            h.Username(username);
            h.Password(password);
        });

        cfg.ConfigureEndpoints(ctx);
    });
});

// ─── HTTP Clients ─────────────────────────────────────────────────────────────
builder.Services.AddHttpClient("Youverify", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Youverify:BaseUrl"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
}).AddStandardResilienceHandler();

builder.Services.AddHttpClient("Paystack", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Paystack:BaseUrl"]!);
    c.DefaultRequestHeaders.Authorization =
        new("Bearer", builder.Configuration["Paystack:SecretKey"]);
}).AddStandardResilienceHandler();

builder.Services.AddHttpClient("Flutterwave", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Flutterwave:BaseUrl"]!);
    c.DefaultRequestHeaders.Authorization =
        new("Bearer", builder.Configuration["Flutterwave:SecretKey"]);
}).AddStandardResilienceHandler();

// ─── Application Services ─────────────────────────────────────────────────────
builder.Services.AddScoped<JwtService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<PaystackGateway>();
builder.Services.AddScoped<FlutterwaveGateway>();
builder.Services.AddScoped<PaymentGatewayOrchestrator>();
builder.Services.AddScoped<YouverifyClient>();
builder.Services.AddScoped<NINResolutionService>();
builder.Services.AddTransient<ReceiptJobService>();
builder.Services.AddScoped<ReceiptPdfGenerator>();
builder.Services.AddScoped<BlobStorageService>();
builder.Services.AddScoped<EmailService>();

// ─── Feature Handlers ────────────────────────────────────────────────────────
builder.Services.AddScoped<LoginHandler>();
builder.Services.AddScoped<LoginValidator>();
builder.Services.AddScoped<OnboardStateHandler>();
builder.Services.AddScoped<OnboardStateValidator>();
builder.Services.AddScoped<OnboardOperatorHandler>();
builder.Services.AddScoped<OnboardOperatorValidator>();
builder.Services.AddScoped<UpdateBankingConfigHandler>();
builder.Services.AddScoped<UpdateBankingConfigValidator>();
builder.Services.AddScoped<SetIdentityProviderHandler>();
builder.Services.AddScoped<SetIdentityProviderValidator>();
builder.Services.AddScoped<ProcessSinglePaymentHandler>();
builder.Services.AddScoped<ProcessSinglePaymentValidator>();
builder.Services.AddScoped<GetPaymentStatusHandler>();
builder.Services.AddScoped<UploadBulkPaymentsHandler>();
builder.Services.AddScoped<ConfirmBulkBatchHandler>();
builder.Services.AddScoped<GetBatchStatusHandler>();
builder.Services.AddScoped<GetBulkErrorReportHandler>();
builder.Services.AddScoped<GetReceiptUrlHandler>();
builder.Services.AddScoped<GetNINFailuresHandler>();
builder.Services.AddScoped<ReplayNINFailureHandler>();
builder.Services.AddScoped<ManuallyResolveNINHandler>();
builder.Services.AddScoped<ManuallyResolveNINValidator>();
// Reports
builder.Services.AddScoped<GetDailyReportHandler>();
builder.Services.AddScoped<GetWeeklyReportHandler>();
builder.Services.AddScoped<GetMonthlyReportHandler>();
builder.Services.AddScoped<ExportReportHandler>();
// Admin
builder.Services.AddScoped<GetStatesHandler>();
builder.Services.AddScoped<GetOperatorsHandler>();
builder.Services.AddScoped<SuspendOperatorHandler>();
builder.Services.AddScoped<SuspendOperatorValidator>();
builder.Services.AddScoped<GetGatewayStatusHandler>();

// ─── OpenAPI ──────────────────────────────────────────────────────────────────
builder.Services.AddOpenApi();

var app = builder.Build();

// ─── Middleware pipeline ───────────────────────────────────────────────────────
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<TenantMiddleware>();

// ─── Health check ─────────────────────────────────────────────────────────────
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }))
   .AllowAnonymous()
   .WithTags("Health");

// ─── API Endpoints ────────────────────────────────────────────────────────────
var api = app.MapGroup("/api/v1");
LoginEndpoint.Map(api);
OnboardStateEndpoint.Map(api);
OnboardOperatorEndpoint.Map(api);
UpdateBankingConfigEndpoint.Map(api);
SetIdentityProviderEndpoint.Map(api);
ProcessSinglePaymentEndpoint.Map(api);
GetPaymentStatusEndpoint.Map(api);
UploadBulkPaymentsEndpoint.Map(api);
ConfirmBulkBatchEndpoint.Map(api);
GetBatchStatusEndpoint.Map(api);
GetBulkErrorReportEndpoint.Map(api);
GetReceiptUrlEndpoint.Map(api);
GetNINFailuresEndpoint.Map(api);
ReplayNINFailureEndpoint.Map(api);
ManuallyResolveNINEndpoint.Map(api);
// Reports
GetDailyReportEndpoint.Map(api);
GetWeeklyReportEndpoint.Map(api);
GetMonthlyReportEndpoint.Map(api);
ExportReportEndpoint.Map(api);
// Admin
GetStatesEndpoint.Map(api);
GetOperatorsEndpoint.Map(api);
SuspendOperatorEndpoint.Map(api);
GetGatewayStatusEndpoint.Map(api);

// ─── Hangfire dashboard ───────────────────────────────────────────────────────
app.UseHangfireDashboard("/hangfire");

// ─── OpenAPI docs ─────────────────────────────────────────────────────────────
app.MapOpenApi();
app.MapScalarApiReference("/scalar/v1");

// ─── Auto-migrate on startup ──────────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

await app.RunAsync();

public partial class Program { }
