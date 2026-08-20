using FluentValidation;
using GWTP.Api.Common.Extensions;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Onboarding;

// ─── Request ──────────────────────────────────────────────────────────────────

public record SetIdentityProviderRequest(
    string Provider,
    string ClientId,
    string ClientSecret);

// ─── Response ─────────────────────────────────────────────────────────────────

public record SetIdentityProviderResponse(
    Guid ConfigId,
    string Provider,
    string ClientId,
    bool IsActive);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class SetIdentityProviderValidator : AbstractValidator<SetIdentityProviderRequest>
{
    private static readonly string[] SupportedProviders = ["Youverify"];

    public SetIdentityProviderValidator()
    {
        RuleFor(x => x.Provider)
            .NotEmpty()
            .Must(p => SupportedProviders.Contains(p, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Provider must be one of: {string.Join(", ", SupportedProviders)}.");
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ClientSecret).NotEmpty().MaximumLength(500);
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class SetIdentityProviderHandler(
    AppDbContext db,
    IConfiguration config,
    ILogger<SetIdentityProviderHandler> logger)
{
    public async Task<SetIdentityProviderResponse> Handle(
        Guid stateId,
        SetIdentityProviderRequest request,
        CancellationToken ct)
    {
        var stateExists = await db.States
            .IgnoreQueryFilters()
            .AnyAsync(s => s.Id == stateId && !s.IsDeleted, ct);

        if (!stateExists)
            throw new KeyNotFoundException($"State {stateId} not found.");

        var jwtSecret = config["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is not configured.");

        var encryptedSecret = EncryptionHelper.Encrypt(request.ClientSecret, jwtSecret);

        // Deactivate any existing active config for this state
        var existing = await db.StateIdentityConfigs
            .IgnoreQueryFilters()
            .Where(c => c.StateId == stateId && c.IsActive)
            .ToListAsync(ct);

        foreach (var cfg in existing)
            cfg.IsActive = false;

        var identityConfig = new StateIdentityConfig
        {
            Id = Guid.NewGuid(),
            StateId = stateId,
            Provider = request.Provider,
            ClientId = request.ClientId,
            ClientSecret = encryptedSecret,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.StateIdentityConfigs.Add(identityConfig);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Identity provider set for StateId={StateId} Provider={Provider}",
            stateId, request.Provider);

        return new SetIdentityProviderResponse(
            ConfigId: identityConfig.Id,
            Provider: identityConfig.Provider,
            ClientId: identityConfig.ClientId,
            IsActive: identityConfig.IsActive);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class SetIdentityProviderEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/onboarding/states/{stateId:guid}/identity-provider", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("SetIdentityProvider")
           .WithSummary("Set or update the NIN identity verification provider credentials for a state")
           .WithTags("Onboarding")
           .Produces<ApiResponse<SetIdentityProviderResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(
        Guid stateId,
        SetIdentityProviderRequest request,
        SetIdentityProviderHandler handler,
        SetIdentityProviderValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<SetIdentityProviderResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(stateId, request, ct);
            return Results.Ok(ApiResponse.Ok(result, "Identity provider configured successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(ApiResponse.Fail<SetIdentityProviderResponse>("NOT_FOUND", ex.Message));
        }
    }
}
