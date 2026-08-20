using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Identity;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.NIN;

// ─── Response ─────────────────────────────────────────────────────────────────

public record ReplayNINFailureResponse(
    Guid FailureId,
    string Status,
    string? ResolvedIdentity);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class ReplayNINFailureHandler(
    AppDbContext db,
    NINResolutionService ninService,
    ITenantContext tenant,
    ILogger<ReplayNINFailureHandler> logger)
{
    public async Task<ReplayNINFailureResponse> Handle(Guid failureId, CancellationToken ct)
    {
        var failure = await db.NINResolutionFailures
            .FirstOrDefaultAsync(f => f.Id == failureId, ct);

        if (failure is null)
            throw new KeyNotFoundException($"NIN failure {failureId} not found.");

        if (failure.Status is NINFailureStatus.Resolved or NINFailureStatus.ManuallyResolved)
            throw new InvalidOperationException(
                $"Failure is already in status '{failure.Status}' and cannot be replayed.");

        var oldStatus = failure.Status;
        failure.Status = NINFailureStatus.Replaying;
        await db.SaveChangesAsync(ct);

        PlayerIdentity? identity = null;
        string newStatus;

        try
        {
            identity = await ninService.ResolveAsync(
                failure.NIN, failure.StateId,
                requestId: failure.RequestId, batchId: failure.BatchId, ct);

            failure.Status = NINFailureStatus.Resolved;
            failure.ResolvedAt = DateTime.UtcNow;
            newStatus = "Resolved";

            logger.LogInformation("NIN failure {FailureId} resolved via replay", failureId);
        }
        catch (NINResolutionFailedException ex)
        {
            failure.Status = NINFailureStatus.Failed;
            failure.AttemptCount++;
            failure.LastError = ex.Message;
            failure.LastAttemptAt = DateTime.UtcNow;
            newStatus = "Failed";

            logger.LogWarning("NIN failure {FailureId} replay failed: {Error}", failureId, ex.Message);
        }

        await db.SaveChangesAsync(ct);

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            StateId = failure.StateId,
            EntityType = "NINResolutionFailure",
            EntityId = failureId,
            Action = "Replay",
            PerformedBy = tenant.UserId ?? "unknown",
            OldValues = $"{{\"status\":\"{oldStatus}\"}}",
            NewValues = $"{{\"status\":\"{newStatus}\"}}",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return new ReplayNINFailureResponse(
            FailureId: failureId,
            Status: newStatus,
            ResolvedIdentity: identity?.FullName);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class ReplayNINFailureEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/nin-failures/{failureId:guid}/replay", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("ReplayNINFailure")
           .WithSummary("Re-attempt NIN resolution via Youverify for a failed record")
           .WithTags("NIN")
           .Produces<ApiResponse<ReplayNINFailureResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        Guid failureId,
        ReplayNINFailureHandler handler,
        CancellationToken ct)
    {
        try
        {
            var result = await handler.Handle(failureId, ct);
            return Results.Ok(ApiResponse.Ok(result));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(
                ApiResponse.Fail<ReplayNINFailureResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(
                ApiResponse.Fail<ReplayNINFailureResponse>("INVALID_STATE", ex.Message));
        }
    }
}
