using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.NIN;

// ─── Request ──────────────────────────────────────────────────────────────────

public record ManuallyResolveNINRequest(
    string FullName,
    ResidencyStatus ResidencyStatus,
    string? ReviewNotes);

// ─── Response ─────────────────────────────────────────────────────────────────

public record ManuallyResolveNINResponse(
    Guid FailureId,
    Guid PlayerIdentityId,
    string FullName,
    string ResidencyStatus);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class ManuallyResolveNINValidator : AbstractValidator<ManuallyResolveNINRequest>
{
    public ManuallyResolveNINValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ResidencyStatus)
            .IsInEnum().WithMessage("ResidencyStatus must be 'Resident' or 'NonResident'.");
        RuleFor(x => x.ReviewNotes).MaximumLength(500);
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class ManuallyResolveNINHandler(
    AppDbContext db,
    ITenantContext tenant,
    ILogger<ManuallyResolveNINHandler> logger)
{
    public async Task<ManuallyResolveNINResponse> Handle(
        Guid failureId,
        ManuallyResolveNINRequest request,
        CancellationToken ct)
    {
        var failure = await db.NINResolutionFailures
            .FirstOrDefaultAsync(f => f.Id == failureId, ct);

        if (failure is null)
            throw new KeyNotFoundException($"NIN failure {failureId} not found.");

        if (failure.Status is NINFailureStatus.Resolved or NINFailureStatus.ManuallyResolved)
            throw new InvalidOperationException(
                $"Failure is already '{failure.Status}' and cannot be resolved again.");

        // Upsert PlayerIdentity with admin-provided data
        var existing = await db.PlayerIdentities
            .FirstOrDefaultAsync(p => p.NIN == failure.NIN, ct);

        Guid identityId;
        if (existing is not null)
        {
            existing.FullName = request.FullName;
            existing.ResidencyStatus = request.ResidencyStatus;
            existing.VerificationSource = "Manual";
            existing.LastVerifiedAt = DateTime.UtcNow;
            identityId = existing.Id;
        }
        else
        {
            var identity = new PlayerIdentity
            {
                Id = Guid.NewGuid(),
                NIN = failure.NIN,
                FullName = request.FullName,
                ResidencyStatus = request.ResidencyStatus,
                VerificationSource = "Manual",
                LastVerifiedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            };
            db.PlayerIdentities.Add(identity);
            identityId = identity.Id;
        }

        var oldStatus = failure.Status;
        failure.Status = NINFailureStatus.ManuallyResolved;
        failure.ReviewNotes = request.ReviewNotes;
        failure.ResolvedBy = tenant.UserId ?? "unknown";
        failure.ResolvedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            StateId = failure.StateId,
            EntityType = "NINResolutionFailure",
            EntityId = failureId,
            Action = "ManualResolve",
            PerformedBy = tenant.UserId ?? "unknown",
            OldValues = $"{{\"status\":\"{oldStatus}\"}}",
            NewValues = $"{{\"status\":\"ManuallyResolved\",\"fullName\":\"{request.FullName}\"}}",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "NIN failure {FailureId} manually resolved by {User}",
            failureId, tenant.UserId);

        return new ManuallyResolveNINResponse(
            FailureId: failureId,
            PlayerIdentityId: identityId,
            FullName: request.FullName,
            ResidencyStatus: request.ResidencyStatus.ToString());
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class ManuallyResolveNINEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/nin-failures/{failureId:guid}/resolve", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("ManuallyResolveNIN")
           .WithSummary("Manually supply identity data to resolve a NIN failure")
           .WithTags("NIN")
           .Produces<ApiResponse<ManuallyResolveNINResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        Guid failureId,
        ManuallyResolveNINRequest request,
        ManuallyResolveNINHandler handler,
        ManuallyResolveNINValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<ManuallyResolveNINResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(failureId, request, ct);
            return Results.Ok(ApiResponse.Ok(result, "NIN failure manually resolved."));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(
                ApiResponse.Fail<ManuallyResolveNINResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(
                ApiResponse.Fail<ManuallyResolveNINResponse>("INVALID_STATE", ex.Message));
        }
    }
}
