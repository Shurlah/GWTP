using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Onboarding;

// ─── Request ──────────────────────────────────────────────────────────────────

public record OnboardStateRequest(
    string StateName,
    string StateCode,
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string ContactRole);

// ─── Response ─────────────────────────────────────────────────────────────────

public record OnboardStateResponse(
    Guid StateId,
    string StateName,
    string StateCode,
    string Status,
    string OnboardingToken,
    string OnboardingUrl);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class OnboardStateValidator : AbstractValidator<OnboardStateRequest>
{
    public OnboardStateValidator()
    {
        RuleFor(x => x.StateName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StateCode).NotEmpty().Length(2, 3).Matches("^[A-Z]+$")
            .WithMessage("StateCode must be 2–3 uppercase letters.");
        RuleFor(x => x.ContactName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(255);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ContactRole).NotEmpty().MaximumLength(100);
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class OnboardStateHandler(
    AppDbContext db,
    IConfiguration config,
    ILogger<OnboardStateHandler> logger)
{
    public async Task<OnboardStateResponse> Handle(OnboardStateRequest request, CancellationToken ct)
    {
        var exists = await db.States
            .IgnoreQueryFilters()
            .AnyAsync(s => s.StateCode == request.StateCode.ToUpperInvariant(), ct);

        if (exists)
            throw new InvalidOperationException($"State with code '{request.StateCode}' already exists.");

        var tempPassword = GenerateTempPassword();
        var token = GenerateOnboardingToken();

        var state = new State
        {
            Id = Guid.NewGuid(),
            StateName = request.StateName,
            StateCode = request.StateCode.ToUpperInvariant(),
            ContactName = request.ContactName,
            ContactEmail = request.ContactEmail,
            ContactPhone = request.ContactPhone,
            ContactRole = request.ContactRole,
            Status = StateStatus.Pending,
            OnboardingToken = token,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
            MustChangePassword = true,
            CurrentReceiptYear = DateTime.UtcNow.Year,
            CreatedAt = DateTime.UtcNow
        };

        db.States.Add(state);
        await db.SaveChangesAsync(ct);

        var portalBase = config["App:PortalBaseUrl"] ?? "https://portal.gwtp.ng";

        logger.LogInformation(
            "State onboarded: {StateName} ({StateCode}) Id={StateId}",
            state.StateName, state.StateCode, state.Id);

        return new OnboardStateResponse(
            StateId: state.Id,
            StateName: state.StateName,
            StateCode: state.StateCode,
            Status: state.Status.ToString(),
            OnboardingToken: token,
            OnboardingUrl: $"{portalBase}/onboard?token={token}");
    }

    private static string GenerateTempPassword() =>
        $"tmp_{Convert.ToBase64String(Guid.NewGuid().ToByteArray())[..10]}";

    private static string GenerateOnboardingToken() =>
        $"tok_{Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant()}";
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class OnboardStateEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/onboarding/states", Handle)
           .RequireAuthorization("SuperAdminPolicy")
           .WithName("OnboardState")
           .WithSummary("Register a new state as a tenant")
           .WithTags("Onboarding")
           .Produces<ApiResponse<OnboardStateResponse>>(StatusCodes.Status201Created)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        OnboardStateRequest request,
        OnboardStateHandler handler,
        OnboardStateValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<OnboardStateResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(request, ct);
            return Results.Created($"/api/v1/admin/states/{result.StateId}",
                ApiResponse.Ok(result, "State registered successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(ApiResponse.Fail<OnboardStateResponse>(
                "DUPLICATE_STATE_CODE", ex.Message));
        }
    }
}
