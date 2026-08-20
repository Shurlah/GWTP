# CLAUDE.md — Gaming Withholding Tax Platform (GWTP)

> This file is the **authoritative instruction set** for Claude Code on this project.
> Read it fully before writing any code. Every decision here was made deliberately.

---

## Project Identity

**Name:** Gaming Withholding Tax Platform (GWTP)
**Purpose:** Automated withholding tax collection from gaming/betting winnings — Nigerian market
**Regulatory basis:** JTB Withholding Regulations 2024, NTAA 2025
**Architecture:** Vertical Slice (single ASP.NET Core 8 Web API project)
**Database:** PostgreSQL 15 via EF Core 8
**Deployment:** Railway (single service — API + Hangfire workers in one process)

---

## Solution Structure

```
GWTP.sln
└── src/
    └── GWTP.Api/                          ← Single project, everything lives here
        ├── Program.cs                     ← Minimal API registrations + DI
        ├── appsettings.json
        ├── appsettings.Development.json
        ├── Dockerfile                     ← Railway deployment
        ├── railway.toml                   ← Railway config
        │
        ├── Features/                      ← Vertical slices (one folder per feature)
        │   ├── Onboarding/
        │   │   ├── OnboardState.cs        ← Command + Handler + Endpoint + Validator
        │   │   ├── OnboardOperator.cs
        │   │   └── UpdateBankingConfig.cs
        │   │
        │   ├── Payments/
        │   │   ├── ProcessSinglePayment.cs
        │   │   ├── UploadBulkPayments.cs
        │   │   ├── ConfirmBulkBatch.cs
        │   │   ├── GetBatchStatus.cs
        │   │   └── GetPaymentStatus.cs
        │   │
        │   ├── NIN/
        │   │   ├── ResolveNIN.cs
        │   │   ├── GetNINFailures.cs
        │   │   ├── ReplayNINFailure.cs
        │   │   └── ManuallyResolveNIN.cs
        │   │
        │   ├── Receipts/
        │   │   ├── GenerateReceipt.cs
        │   │   └── GetReceiptUrl.cs
        │   │
        │   ├── Reports/
        │   │   ├── GetDailyReport.cs
        │   │   ├── GetWeeklyReport.cs
        │   │   ├── GetMonthlyReport.cs
        │   │   └── ExportReport.cs
        │   │
        │   └── Admin/
        │       ├── GetStates.cs
        │       ├── GetOperators.cs
        │       ├── SuspendOperator.cs
        │       └── GetGatewayStatus.cs
        │
        ├── Domain/                        ← Entities, value objects, enums
        │   ├── Entities/
        │   │   ├── State.cs
        │   │   ├── StateBankingConfig.cs
        │   │   ├── StateIdentityConfig.cs
        │   │   ├── Operator.cs
        │   │   ├── PlayerIdentity.cs
        │   │   ├── PaymentRequest.cs
        │   │   ├── BulkPaymentBatch.cs
        │   │   ├── BulkPaymentRow.cs
        │   │   ├── NINResolutionFailure.cs
        │   │   ├── TaxReceipt.cs
        │   │   └── AuditLog.cs
        │   └── Enums/
        │       ├── PaymentStatus.cs
        │       ├── ResidencyStatus.cs
        │       ├── BatchStatus.cs
        │       └── GatewayProvider.cs
        │
        ├── Infrastructure/                ← Cross-cutting implementations
        │   ├── Persistence/
        │   │   ├── AppDbContext.cs
        │   │   ├── Configurations/        ← IEntityTypeConfiguration per entity
        │   │   └── Migrations/
        │   │
        │   ├── Identity/
        │   │   ├── YouverifyClient.cs
        │   │   └── NINResolutionService.cs
        │   │
        │   ├── Payments/
        │   │   ├── IPaymentGateway.cs
        │   │   ├── PaystackGateway.cs
        │   │   ├── FlutterwaveGateway.cs
        │   │   └── PaymentGatewayOrchestrator.cs
        │   │
        │   ├── Notifications/
        │   │   ├── EmailService.cs
        │   │   └── ReceiptPdfGenerator.cs
        │   │
        │   ├── Storage/
        │   │   └── BlobStorageService.cs
        │   │
        │   ├── MultiTenancy/
        │   │   ├── ITenantContext.cs
        │   │   └── TenantMiddleware.cs
        │   │
        │   └── Auth/
        │       └── JwtService.cs          ← JWT issue + validation only
        │
        └── Common/
            ├── Extensions/
            ├── Middleware/
            │   └── RequestLoggingMiddleware.cs
            ├── Models/
            │   ├── ApiResponse.cs
            │   └── PaginatedResult.cs
            └── Constants/
                └── AppConstants.cs
```

---

## Architectural Rules (Enforce Strictly)

### Vertical Slice — What This Means

Each **feature file** is a complete vertical slice. It contains in a single `.cs` file:

```csharp
// Features/Payments/ProcessSinglePayment.cs

// 1. Request DTO
public record ProcessSinglePaymentRequest(...);

// 2. Response DTO
public record ProcessSinglePaymentResponse(...);

// 3. Validator (FluentValidation)
public class ProcessSinglePaymentValidator : AbstractValidator<ProcessSinglePaymentRequest> { }

// 4. Handler (contains ALL business logic for this feature)
internal sealed class ProcessSinglePaymentHandler(AppDbContext db, ...) { }

// 5. Endpoint registration (Minimal API)
public static class ProcessSinglePaymentEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/v1/payments/process", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithTags("Payments");
}
```

**Rules:**
- No MediatR. Handlers are plain classes injected directly.
- No repository pattern. Use `AppDbContext` directly in handlers.
- No service layer between handler and DbContext.
- Handlers are `internal sealed class`.
- One file per feature. No splitting a feature across files.
- Shared infrastructure (gateways, email, PDF) lives in `/Infrastructure/`.

### Multi-Tenancy Rules

```csharp
// ALWAYS filter by TenantId (StateId). Never query without it.
// BAD:
var txns = await db.PaymentRequests.ToListAsync();

// GOOD:
var stateId = tenantContext.StateId; // Extracted from JWT claim "state_id"
var txns = await db.PaymentRequests
    .Where(p => p.StateId == stateId)
    .ToListAsync();

// AppDbContext has global query filters for all tenant-scoped entities
// DO NOT call .IgnoreQueryFilters() without explicit approval
```

---

## Technology Stack (Final — Non-Negotiable)

| Concern | Choice | Notes |
|---------|--------|-------|
| Framework | ASP.NET Core 8 Minimal APIs | Vertical slice, no controller boilerplate |
| ORM | EF Core 8 | Direct in handlers, no repositories |
| Database | PostgreSQL 15 (Railway plugin) | Primary store + Hangfire storage |
| Validation | FluentValidation 11 | |
| Background jobs | Hangfire (PostgreSQL storage) | Runs in same process as API |
| Message queue | RabbitMQ via MassTransit | For bulk job event publishing |
| Auth | JWT Bearer only | All actors use JWT — operators, state admins, super admins |
| Email | SendGrid | |
| PDF | QuestPDF | |
| Identity verification | Youverify NIN API | |
| Payment primary | Paystack | Sub-account split model |
| Payment fallback | Flutterwave | Circuit-breaker failover |
| File parsing | CsvHelper + EPPlus | CSV and Excel |
| Blob storage | Cloudinary or Supabase Storage | Railway-friendly, no Azure |
| Logging | Serilog → Console + Rolling file | Console for Railway log drain, file for local |
| Resilience | Polly | Retry, circuit breaker, timeout |
| Mapping | Mapster | |
| Testing | xUnit + Testcontainers | Integration tests with real PostgreSQL |
| Deployment | Railway | Single service, Dockerfile-based |

### Removed / Not Used
- ❌ Redis / distributed cache — not needed at this scale, use in-process memory cache
- ❌ Azure Blob Storage — use Cloudinary or Supabase Storage instead
- ❌ Application Insights / Datadog — Serilog to console/file only
- ❌ Kubernetes / Docker Swarm — Railway handles all orchestration
- ❌ Azure Key Vault — use Railway environment variables for secrets
- ❌ API key + HMAC auth — JWT only (simpler, consistent across all actors)

---

## NuGet Packages

```xml
<!-- GWTP.Api.csproj -->
<PackageReference Include="Microsoft.AspNetCore.OpenApi" Version="8.0.*" />
<PackageReference Include="Scalar.AspNetCore" Version="1.*" />
<PackageReference Include="Microsoft.EntityFrameworkCore" Version="8.0.*" />
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="8.0.*" />
<PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="8.0.*" />
<PackageReference Include="FluentValidation" Version="11.*" />
<PackageReference Include="Hangfire.AspNetCore" Version="1.8.*" />
<PackageReference Include="Hangfire.PostgreSql" Version="1.20.*" />
<PackageReference Include="MassTransit.RabbitMQ" Version="8.*" />
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="8.0.*" />
<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="7.*" />
<PackageReference Include="SendGrid" Version="9.*" />
<PackageReference Include="QuestPDF" Version="2024.*" />
<PackageReference Include="CsvHelper" Version="33.*" />
<PackageReference Include="EPPlus" Version="7.*" />
<PackageReference Include="Polly.Extensions.Http" Version="3.*" />
<PackageReference Include="Mapster" Version="7.*" />
<PackageReference Include="Serilog.AspNetCore" Version="8.*" />
<PackageReference Include="Serilog.Sinks.File" Version="5.*" />
```

```xml
<!-- GWTP.Tests.csproj -->
<PackageReference Include="xunit" Version="2.*" />
<PackageReference Include="Testcontainers.PostgreSql" Version="3.*" />
<PackageReference Include="FluentAssertions" Version="6.*" />
<PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="8.*" />
<PackageReference Include="NSubstitute" Version="5.*" />
```

---

## Authentication — JWT Only

**All actors use JWT Bearer tokens.** No API keys, no HMAC.

```
Actor             | JWT Claims
──────────────────|──────────────────────────────────────
Operator          | role=Operator, operator_id=uuid, state_id=uuid
State Admin       | role=StateAdmin, state_id=uuid
State Finance     | role=StateFinance, state_id=uuid
Super Admin       | role=SuperAdmin
```

```csharp
// Infrastructure/Auth/JwtService.cs
public class JwtService(IConfiguration config)
{
    private readonly string _secret = config["Jwt:Secret"]!;
    private readonly string _issuer = config["Jwt:Issuer"]!;
    private readonly string _audience = config["Jwt:Audience"]!;

    public string GenerateToken(string userId, string role,
        Guid? stateId = null, Guid? operatorId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role),
        };

        if (stateId.HasValue)
            claims.Add(new("state_id", stateId.Value.ToString()));

        if (operatorId.HasValue)
            claims.Add(new("operator_id", operatorId.Value.ToString()));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

// Program.cs registration:
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
    options.AddPolicy("OperatorPolicy",
        p => p.RequireRole("Operator"));
    options.AddPolicy("StateAdminPolicy",
        p => p.RequireRole("StateAdmin", "SuperAdmin"));
    options.AddPolicy("SuperAdminPolicy",
        p => p.RequireRole("SuperAdmin"));
});
```

---

## Logging — Serilog to Console + File

No monitoring services. No Application Insights. Just structured logs.

```csharp
// Program.cs
builder.Host.UseSerilog((ctx, cfg) =>
{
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
           outputTemplate:
               "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");
});
```

**Railway** captures stdout automatically — Console sink is the production log drain.

**Log levels:**
- `Information` — successful operations, payment processed, batch completed
- `Warning` — NIN lookup failed, gateway retry, slow queries
- `Error` — payment gateway failure, DB error, unhandled exception
- `Critical` — data integrity issue, all gateways failed

**Never log raw NIN.** Always mask: `nin[..3] + "****" + nin[^2..]`

---

## Deployment — Railway

### Dockerfile

```dockerfile
# src/GWTP.Api/Dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/GWTP.Api/GWTP.Api.csproj", "src/GWTP.Api/"]
RUN dotnet restore "src/GWTP.Api/GWTP.Api.csproj"
COPY . .
WORKDIR "/src/src/GWTP.Api"
RUN dotnet build "GWTP.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "GWTP.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Create logs directory
RUN mkdir -p /app/logs

ENTRYPOINT ["dotnet", "GWTP.Api.dll"]
```

### railway.toml

```toml
[build]
builder = "DOCKERFILE"
dockerfilePath = "src/GWTP.Api/Dockerfile"

[deploy]
startCommand = "dotnet GWTP.Api.dll"
healthcheckPath = "/health"
healthcheckTimeout = 30
restartPolicyType = "ON_FAILURE"
restartPolicyMaxRetries = 3
```

### Railway Environment Variables

Set these in the Railway dashboard under your service's Variables tab:

```
# Database (Railway PostgreSQL plugin — auto-provided)
DATABASE_URL=postgresql://...   ← Set automatically by Railway plugin

# App reads it as:
ConnectionStrings__DefaultConnection=Host=xxx;Port=5432;Database=gwtp;...

# RabbitMQ (Railway plugin or CloudAMQP free tier)
RABBITMQ_URL=amqp://user:pass@host:5672/vhost

# JWT
Jwt__Secret=your_very_long_random_secret_here_minimum_32_chars
Jwt__Issuer=https://your-service.railway.app
Jwt__Audience=gwtp-api

# Paystack
Paystack__SecretKey=sk_live_xxx
Paystack__BaseUrl=https://api.paystack.co
Paystack__PlatformSubAccount=ACCT_xxx

# Flutterwave
Flutterwave__SecretKey=FLWSECK_LIVE_xxx
Flutterwave__BaseUrl=https://api.flutterwave.com/v3

# Youverify
Youverify__BaseUrl=https://api.youverify.co
Youverify__DefaultToken=yv_live_xxx

# SendGrid
SendGrid__ApiKey=SG.xxx
SendGrid__FromEmail=receipts@gwtp.ng
SendGrid__FromName=GWTP Tax Receipts
SendGrid__ReceiptTemplateId=d-xxx

# Storage (Cloudinary)
Cloudinary__CloudName=xxx
Cloudinary__ApiKey=xxx
Cloudinary__ApiSecret=xxx

# Environment
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:8080
```

### Railway Services Layout

```
Railway Project: GWTP
├── gwtp-api         ← Main service (Dockerfile). Runs API + Hangfire in one process.
├── gwtp-postgres    ← Railway PostgreSQL plugin
└── gwtp-rabbitmq    ← Railway RabbitMQ plugin (or CloudAMQP free tier)
```

No Redis, no Kubernetes, no separate worker service. The API and background workers share one process and one Railway service.

---

## Database Conventions

- All PKs: `UUID` (`gen_random_uuid()`)
- All timestamps: `TIMESTAMPTZ` (UTC always)
- Money columns: `DECIMAL(18,2)` — never `float` or `double`
- Percentages: `DECIMAL(5,2)` — store as actual (e.g., `70.00` not `0.70`)
- NIN column: `VARCHAR(11)`, never log unmasked
- Soft delete: `IsDeleted BOOLEAN DEFAULT FALSE` + `DeletedAt TIMESTAMPTZ`
- All entities have `CreatedAt TIMESTAMPTZ DEFAULT NOW()`
- Secrets in DB (Youverify keys): AES-256 encrypted using `Jwt:Secret` as key material

### EF Core Configuration Pattern

```csharp
// Always use IEntityTypeConfiguration — never DataAnnotations
public class PaymentRequestConfiguration : IEntityTypeConfiguration<PaymentRequest>
{
    public void Configure(EntityTypeBuilder<PaymentRequest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GrossWinnings).HasColumnType("decimal(18,2)");
        builder.HasIndex(x => new { x.OperatorId, x.OperatorRef }).IsUnique();
        builder.HasIndex(x => new { x.StateId, x.CreatedAt });
    }
}
```

---

## API Conventions

### Response Envelope

```csharp
public record ApiResponse<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public string? ErrorCode { get; init; }
    public Dictionary<string, string[]>? ValidationErrors { get; init; }
}

// HTTP status codes:
// 200 OK           — successful GET
// 201 Created      — successful POST creating a resource
// 202 Accepted     — async operation queued
// 400 Bad Request  — validation failure
// 401 Unauthorized — missing or invalid JWT
// 403 Forbidden    — valid JWT, insufficient role
// 404 Not Found    — resource not found
// 409 Conflict     — duplicate operatorRef
// 422 Unprocessable — NIN resolution failure
// 503 Unavailable  — all payment gateways down
```

---

## Tax Calculation — Exact Implementation

```csharp
public static class TaxCalculator
{
    public static TaxCalculationResult Calculate(
        decimal grossWinnings,
        decimal deductibleStake,
        decimal lossesIncurred,
        ResidencyStatus residency)
    {
        var netWinnings = grossWinnings - deductibleStake - lossesIncurred;

        if (netWinnings <= 0)
            return TaxCalculationResult.NoTax(grossWinnings);

        var rate = residency == ResidencyStatus.NonResident ? 0.15m : 0.05m;
        var taxAmount = Math.Round(netWinnings * rate, 2, MidpointRounding.AwayFromZero);
        var winnerPayout = grossWinnings - taxAmount;

        return new TaxCalculationResult(
            NetWinnings: netWinnings,
            TaxRate: rate,
            TaxAmount: taxAmount,
            WinnerNetPayout: winnerPayout);
    }
}
```

---

## Security Rules (Never Violate)

1. **NIN is PII** — never log raw NIN. Mask always: `nin[..3] + "****" + nin[^2..]`
2. **JWT secret** — never in appsettings.json. Railway env var only.
3. **Youverify credentials** — AES-256 encrypted before storing in DB
4. **Idempotency** — check `operatorRef` uniqueness before ANY payment processing
5. **Tenant isolation** — every query touching financial data MUST have `StateId` filter
6. **Audit logging** — every financial record mutation is audit logged
7. **No secrets in code** — all secrets via Railway environment variables

---

## What Claude Code Should Do

When asked to implement a feature:

1. **Read this file first** — understand the pattern before writing code
2. **Create one file per feature** in the correct `Features/` subfolder
3. **Include** in that file: Request, Response, Validator, Handler, Endpoint
4. **Register** the endpoint in Program.cs via the extension method pattern
5. **Add EF migration** if the feature requires schema changes
6. **Write one integration test** per feature
7. **Never** add MediatR, repositories, or service layers
8. **Always** add tenant isolation to queries touching financial data
9. **Always** mask NIN in log statements
10. **Never** add Redis, Application Insights, or Azure Key Vault
11. **Run** `dotnet build` and `dotnet test` before declaring done
