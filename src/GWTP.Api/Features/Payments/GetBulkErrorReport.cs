using System.Globalization;
using CsvHelper;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Payments;

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetBulkErrorReportHandler(
    AppDbContext db,
    ITenantContext tenant)
{
    public async Task<(Stream CsvStream, string FileName)?> Handle(Guid batchId, CancellationToken ct)
    {
        var operatorId = tenant.OperatorId;

        var batchExists = await db.BulkPaymentBatches
            .AnyAsync(b => b.Id == batchId
                && (operatorId == null || b.OperatorId == operatorId), ct);

        if (!batchExists) return null;

        var errorRows = await db.BulkPaymentRows
            .Where(r => r.BatchId == batchId
                && (r.Status == BulkRowStatus.Invalid || r.Status == BulkRowStatus.Failed))
            .OrderBy(r => r.RowNumber)
            .Select(r => new
            {
                r.RowNumber,
                r.OperatorRef,
                r.NIN,
                r.Email,
                r.GrossWinnings,
                r.DeductibleStake,
                r.LossesIncurred,
                r.AccountNumber,
                r.BankCode,
                r.Status,
                r.ErrorMessage
            })
            .ToListAsync(ct);

        var ms = new MemoryStream();
        await using var writer = new StreamWriter(ms, leaveOpen: true);
        await using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

        // Header
        csv.WriteField("row_number");
        csv.WriteField("operator_ref");
        csv.WriteField("nin_masked");
        csv.WriteField("email");
        csv.WriteField("gross_winnings");
        csv.WriteField("deductible_stake");
        csv.WriteField("losses_incurred");
        csv.WriteField("account_number");
        csv.WriteField("bank_code");
        csv.WriteField("status");
        csv.WriteField("error_message");
        await csv.NextRecordAsync();

        foreach (var r in errorRows)
        {
            var maskedNin = r.NIN.Length >= 5
                ? r.NIN[..3] + "****" + r.NIN[^2..]
                : "***";

            csv.WriteField(r.RowNumber);
            csv.WriteField(r.OperatorRef);
            csv.WriteField(maskedNin);
            csv.WriteField(r.Email);
            csv.WriteField(r.GrossWinnings);
            csv.WriteField(r.DeductibleStake);
            csv.WriteField(r.LossesIncurred);
            csv.WriteField(r.AccountNumber);
            csv.WriteField(r.BankCode);
            csv.WriteField(r.Status.ToString());
            csv.WriteField(r.ErrorMessage);
            await csv.NextRecordAsync();
        }

        await writer.FlushAsync(ct);
        ms.Position = 0;

        return (ms, $"errors_{batchId:N}.csv");
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetBulkErrorReportEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/payments/bulk/{batchId:guid}/errors", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("GetBulkErrorReport")
           .WithSummary("Download a CSV of invalid or failed rows from a bulk batch")
           .WithTags("Payments")
           .Produces(StatusCodes.Status200OK, contentType: "text/csv")
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(
        Guid batchId,
        GetBulkErrorReportHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(batchId, ct);

        if (result is null)
            return Results.NotFound(ApiResponse.Fail<object>(
                "NOT_FOUND", $"Batch {batchId} not found."));

        var (stream, fileName) = result.Value;
        return Results.File(stream, "text/csv", fileName);
    }
}
