using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Payments;

// ─── Response ─────────────────────────────────────────────────────────────────

public record GetBatchStatusResponse(
    Guid BatchId,
    string Status,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int ProcessedRows,
    int SuccessRows,
    int FailedRows,
    string? OriginalFileName,
    DateTime CreatedAt,
    DateTime? CompletedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetBatchStatusHandler(
    AppDbContext db,
    ITenantContext tenant)
{
    public async Task<GetBatchStatusResponse?> Handle(Guid batchId, CancellationToken ct)
    {
        var operatorId = tenant.OperatorId;

        var batch = await db.BulkPaymentBatches
            .FirstOrDefaultAsync(b => b.Id == batchId
                && (operatorId == null || b.OperatorId == operatorId), ct);

        if (batch is null) return null;

        return new GetBatchStatusResponse(
            BatchId: batch.Id,
            Status: batch.Status.ToString(),
            TotalRows: batch.TotalRows,
            ValidRows: batch.ValidRows,
            InvalidRows: batch.InvalidRows,
            ProcessedRows: batch.ProcessedRows,
            SuccessRows: batch.SuccessRows,
            FailedRows: batch.FailedRows,
            OriginalFileName: batch.OriginalFileName,
            CreatedAt: batch.CreatedAt,
            CompletedAt: batch.CompletedAt);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetBatchStatusEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/payments/bulk/{batchId:guid}/status", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("GetBatchStatus")
           .WithSummary("Get the processing status and progress of a bulk batch")
           .WithTags("Payments")
           .Produces<ApiResponse<GetBatchStatusResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(
        Guid batchId,
        GetBatchStatusHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(batchId, ct);

        return result is null
            ? Results.NotFound(ApiResponse.Fail<GetBatchStatusResponse>(
                "NOT_FOUND", $"Batch {batchId} not found."))
            : Results.Ok(ApiResponse.Ok(result));
    }
}
