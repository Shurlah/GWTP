using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Payments;

using GWTP.Api.Common.Models;

// ─── Response ─────────────────────────────────────────────────────────────────

public record ConfirmBulkBatchResponse(
    Guid BatchId,
    int ValidRows,
    int ChunksQueued,
    string Status);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class ConfirmBulkBatchHandler(
    AppDbContext db,
    ITenantContext tenant,
    IPublishEndpoint publish,
    ILogger<ConfirmBulkBatchHandler> logger)
{
    private const int ChunkSize = 100;

    public async Task<ConfirmBulkBatchResponse> Handle(Guid batchId, CancellationToken ct)
    {
        var operatorId = tenant.OperatorId
            ?? throw new InvalidOperationException("Operator context is required.");

        var batch = await db.BulkPaymentBatches
            .FirstOrDefaultAsync(b => b.Id == batchId && b.OperatorId == operatorId, ct);

        if (batch is null)
            throw new KeyNotFoundException($"Batch {batchId} not found.");

        if (batch.Status != BatchStatus.AwaitingConfirmation)
            throw new InvalidOperationException(
                $"Batch cannot be confirmed in status '{batch.Status}'. Expected 'AwaitingConfirmation'.");

        if (batch.ValidRows == 0)
            throw new InvalidOperationException("Batch has no valid rows to process.");

        var validRowIds = await db.BulkPaymentRows
            .Where(r => r.BatchId == batchId && r.Status == BulkRowStatus.Valid)
            .Select(r => r.Id)
            .ToListAsync(ct);

        // Chunk into groups of ChunkSize and publish each chunk
        var chunks = validRowIds
            .Select((id, i) => (Id: id, Chunk: i / ChunkSize))
            .GroupBy(x => x.Chunk)
            .Select(g => g.Select(x => x.Id).ToList())
            .ToList();

        foreach (var chunk in chunks)
        {
            await publish.Publish(
                new BulkChunkReadyMessage(batch.Id, chunk, batch.StateId), ct);
        }

        batch.Status = BatchStatus.Processing;
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Batch {BatchId} confirmed: {ValidRows} valid rows → {Chunks} chunks queued",
            batchId, validRowIds.Count, chunks.Count);

        return new ConfirmBulkBatchResponse(
            BatchId: batch.Id,
            ValidRows: validRowIds.Count,
            ChunksQueued: chunks.Count,
            Status: batch.Status.ToString());
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class ConfirmBulkBatchEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/payments/bulk/{batchId:guid}/confirm", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("ConfirmBulkBatch")
           .WithSummary("Confirm and begin processing a validated bulk payment batch")
           .WithTags("Payments")
           .Produces<ApiResponse<ConfirmBulkBatchResponse>>(StatusCodes.Status202Accepted)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(
        Guid batchId,
        ConfirmBulkBatchHandler handler,
        CancellationToken ct)
    {
        try
        {
            var result = await handler.Handle(batchId, ct);
            return Results.Accepted($"/api/v1/payments/bulk/{batchId}/status",
                ApiResponse.Ok(result, "Batch queued for processing."));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(
                ApiResponse.Fail<ConfirmBulkBatchResponse>("NOT_FOUND", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Conflict(
                ApiResponse.Fail<ConfirmBulkBatchResponse>("INVALID_STATE", ex.Message));
        }
    }
}
