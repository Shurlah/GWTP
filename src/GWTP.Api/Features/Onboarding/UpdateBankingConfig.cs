using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Infrastructure.Payments;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Onboarding;

// ─── Request ──────────────────────────────────────────────────────────────────

public record UpdateBankingConfigRequest(
    string IrsName,
    string BankAccountNumber,
    string BankCode,
    string AccountName,
    decimal GovernmentSplitPercent,
    decimal PlatformSplitPercent);

// ─── Response ─────────────────────────────────────────────────────────────────

public record UpdateBankingConfigResponse(
    Guid ConfigId,
    string IrsName,
    string PaystackSubAccountCode,
    decimal GovernmentSplitPercent,
    decimal PlatformSplitPercent);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class UpdateBankingConfigValidator : AbstractValidator<UpdateBankingConfigRequest>
{
    public UpdateBankingConfigValidator()
    {
        RuleFor(x => x.IrsName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BankAccountNumber).NotEmpty().MaximumLength(20);
        RuleFor(x => x.BankCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.AccountName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.GovernmentSplitPercent)
            .GreaterThan(0).LessThan(100)
            .WithMessage("GovernmentSplitPercent must be between 0 and 100.");
        RuleFor(x => x.PlatformSplitPercent)
            .GreaterThan(0).LessThan(100)
            .WithMessage("PlatformSplitPercent must be between 0 and 100.");
        RuleFor(x => x)
            .Must(x => x.GovernmentSplitPercent + x.PlatformSplitPercent == 100)
            .WithMessage("GovernmentSplitPercent and PlatformSplitPercent must sum to 100.");
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class UpdateBankingConfigHandler(
    AppDbContext db,
    PaystackGateway paystack,
    ILogger<UpdateBankingConfigHandler> logger)
{
    public async Task<UpdateBankingConfigResponse> Handle(
        Guid stateId,
        UpdateBankingConfigRequest request,
        CancellationToken ct)
    {
        var stateExists = await db.States
            .IgnoreQueryFilters()
            .AnyAsync(s => s.Id == stateId && !s.IsDeleted, ct);

        if (!stateExists)
            throw new KeyNotFoundException($"State {stateId} not found.");

        var subAccountCode = await paystack.CreateSubAccountAsync(
            businessName: request.IrsName,
            bankCode: request.BankCode,
            accountNumber: request.BankAccountNumber,
            percentageCharge: request.PlatformSplitPercent,
            ct: ct);

        // Deactivate any existing active config for this state
        var existing = await db.StateBankingConfigs
            .IgnoreQueryFilters()
            .Where(c => c.StateId == stateId && c.IsActive)
            .ToListAsync(ct);

        foreach (var cfg in existing)
            cfg.IsActive = false;

        var config = new StateBankingConfig
        {
            Id = Guid.NewGuid(),
            StateId = stateId,
            IrsName = request.IrsName,
            BankAccountNumber = request.BankAccountNumber,
            BankCode = request.BankCode,
            AccountName = request.AccountName,
            GovernmentSplitPercent = request.GovernmentSplitPercent,
            PlatformSplitPercent = request.PlatformSplitPercent,
            PaystackSubAccountCode = subAccountCode,
            IsActive = true,
            ValidFrom = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };

        db.StateBankingConfigs.Add(config);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Banking config updated for StateId={StateId} SubAccount={SubAccountCode}",
            stateId, subAccountCode);

        return new UpdateBankingConfigResponse(
            ConfigId: config.Id,
            IrsName: config.IrsName,
            PaystackSubAccountCode: subAccountCode,
            GovernmentSplitPercent: config.GovernmentSplitPercent,
            PlatformSplitPercent: config.PlatformSplitPercent);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class UpdateBankingConfigEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/onboarding/states/{stateId:guid}/banking", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("UpdateBankingConfig")
           .WithSummary("Set or update the banking/split-payment configuration for a state")
           .WithTags("Onboarding")
           .Produces<ApiResponse<UpdateBankingConfigResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status502BadGateway);

    private static async Task<IResult> Handle(
        Guid stateId,
        UpdateBankingConfigRequest request,
        UpdateBankingConfigHandler handler,
        UpdateBankingConfigValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<UpdateBankingConfigResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(stateId, request, ct);
            return Results.Ok(ApiResponse.Ok(result, "Banking configuration updated successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(ApiResponse.Fail<UpdateBankingConfigResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                ApiResponse.Fail<UpdateBankingConfigResponse>("GATEWAY_ERROR", ex.Message),
                statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
