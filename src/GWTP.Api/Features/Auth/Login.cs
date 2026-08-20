using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Auth;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Auth;

// ─── Request ──────────────────────────────────────────────────────────────────

public record LoginRequest(string Email, string Password, string Type);

// ─── Response ─────────────────────────────────────────────────────────────────

public record LoginResponse(
    string Token,
    DateTime ExpiresAt,
    string Role,
    string? StateCode);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.Type)
            .NotEmpty()
            .Must(t => t is "operator" or "state" or "superadmin")
            .WithMessage("type must be 'operator', 'state', or 'superadmin'.");
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class LoginHandler(
    AppDbContext db,
    JwtService jwt,
    IConfiguration config,
    ILogger<LoginHandler> logger)
{
    public async Task<LoginResponse?> Handle(LoginRequest request, CancellationToken ct)
    {
        return request.Type switch
        {
            "operator" => await HandleOperatorLogin(request, ct),
            "state" => await HandleStateLogin(request, ct),
            "superadmin" => HandleSuperAdminLogin(request),
            _ => null
        };
    }

    private async Task<LoginResponse?> HandleOperatorLogin(LoginRequest request, CancellationToken ct)
    {
        var op = await db.Operators
            .Include(o => o.State)
            .FirstOrDefaultAsync(o => o.ContactEmail == request.Email && !o.IsDeleted, ct);

        if (op is null || !BCrypt.Net.BCrypt.Verify(request.Password, op.PasswordHash))
        {
            logger.LogWarning("Failed operator login attempt for {Email}", request.Email);
            return null;
        }

        if (op.Status == OperatorStatus.Suspended)
        {
            logger.LogWarning("Suspended operator {OperatorId} attempted login", op.Id);
            return null;
        }

        var token = jwt.GenerateToken(op.Id.ToString(), "Operator", op.StateId, op.Id);
        return new LoginResponse(token, DateTime.UtcNow.AddHours(8), "Operator", op.State.StateCode);
    }

    private async Task<LoginResponse?> HandleStateLogin(LoginRequest request, CancellationToken ct)
    {
        var state = await db.States
            .FirstOrDefaultAsync(s => s.ContactEmail == request.Email && !s.IsDeleted, ct);

        if (state is null || state.PasswordHash is null
            || !BCrypt.Net.BCrypt.Verify(request.Password, state.PasswordHash))
        {
            logger.LogWarning("Failed state login attempt for {Email}", request.Email);
            return null;
        }

        var token = jwt.GenerateToken(state.Id.ToString(), "StateAdmin", state.Id);
        return new LoginResponse(token, DateTime.UtcNow.AddHours(8), "StateAdmin", state.StateCode);
    }

    private LoginResponse? HandleSuperAdminLogin(LoginRequest request)
    {
        var superAdminEmail = config["SuperAdmin:Email"];
        var superAdminPassword = config["SuperAdmin:Password"];

        if (string.IsNullOrEmpty(superAdminEmail) || string.IsNullOrEmpty(superAdminPassword))
            return null;

        if (!string.Equals(request.Email, superAdminEmail, StringComparison.OrdinalIgnoreCase)
            || request.Password != superAdminPassword)
        {
            logger.LogWarning("Failed super admin login attempt");
            return null;
        }

        var token = jwt.GenerateToken("superadmin", "SuperAdmin");
        return new LoginResponse(token, DateTime.UtcNow.AddHours(8), "SuperAdmin", null);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class LoginEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/auth/login", Handle)
           .AllowAnonymous()
           .WithName("Login")
           .WithSummary("Authenticate and obtain a JWT token")
           .WithTags("Auth")
           .Produces<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

    private static async Task<IResult> Handle(
        LoginRequest request,
        LoginHandler handler,
        LoginValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<LoginResponse>(
                validation.ToDictionary()));

        var result = await handler.Handle(request, ct);
        if (result is null)
            return Results.Unauthorized();

        return Results.Ok(ApiResponse.Ok(result, "Login successful"));
    }
}
