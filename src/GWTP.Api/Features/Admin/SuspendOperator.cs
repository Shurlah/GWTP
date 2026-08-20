using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Admin;

// ─── Request ──────────────────────────────────────────────────────────────────

public record SuspendOperatorRequest(string? Reason);

// ─── Response ─────────────────────────────────────────────────────────────────

public record SuspendOperatorResponse(
    Guid OperatorId,
    string OperatorName,
    string Status);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class SuspendOperatorValidator : AbstractValidator<SuspendOperatorRequest>
{
    public SuspendOperatorValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class SuspendOperatorHandler(
    AppDbContext db,
    ITenantContext tenant,
    ILogger<SuspendOperatorHandler> logger)
{
    public async Task<SuspendOperatorResponse> Handle(
        Guid operatorId,
        SuspendOperatorRequest request,
        CancellationToken ct)
    {
        var op = await db.Operators
            .FirstOrDefaultAsync(o => o.Id == operatorId && !o.IsDeleted, ct);

        if (op is null)
            throw new KeyNotFoundException($"Operator {operatorId} not found.");

        if (op.Status == OperatorStatus.Suspended)
            throw new InvalidOperationException("Operator is already suspended.");

        var oldStatus = op.Status;
        op.Status = OperatorStatus.Suspended;
        op.UpdatedAt = DateTime.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            StateId = op.StateId,
            EntityType = "Operator",
            EntityId = operatorId,
            Action = "Suspend",
            PerformedBy = tenant.UserId ?? "unknown",
            OldValues = $"{{\"status\":\"{oldStatus}\"}}",
            NewValues = $"{{\"status\":\"Suspended\",\"reason\":\"{request.Reason}\"}}",
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Operator {OperatorId} suspended by {User}: {Reason}",
            operatorId, tenant.UserId, request.Reason);

        return new SuspendOperatorResponse(
            OperatorId: op.Id,
            OperatorName: op.OperatorName,
            Status: op.Status.ToString());
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class SuspendOperatorEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/admin/operators/{operatorId:guid}/suspend", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("SuspendOperator")
           .WithSummary("Suspend an operator, preventing future logins and payment processing")
           .WithTags("Admin")
           .Produces<ApiResponse<SuspendOperatorResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        Guid operatorId,
        SuspendOperatorRequest request,
        SuspendOperatorHandler handler,
        SuspendOperatorValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<SuspendOperatorResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(operatorId, request, ct);
            return Results.Ok(ApiResponse.Ok(result, "Operator suspended successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(
                ApiResponse.Fail<SuspendOperatorResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(
                ApiResponse.Fail<SuspendOperatorResponse>("ALREADY_SUSPENDED", ex.Message));
        }
    }
}
