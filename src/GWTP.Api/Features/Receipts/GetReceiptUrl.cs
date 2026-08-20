using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Receipts;

// ─── Response ─────────────────────────────────────────────────────────────────

public record GetReceiptUrlResponse(
    string ReceiptNumber,
    string ReceiptFileUrl,
    DateTime IssuedAt,
    string WinnerName,
    string NINMasked);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetReceiptUrlHandler(AppDbContext db)
{
    public async Task<GetReceiptUrlResponse?> Handle(string receiptNumber, CancellationToken ct)
    {
        var receipt = await db.TaxReceipts
            .FirstOrDefaultAsync(r => r.ReceiptNumber == receiptNumber, ct);

        if (receipt is null) return null;

        return new GetReceiptUrlResponse(
            ReceiptNumber: receipt.ReceiptNumber,
            ReceiptFileUrl: receipt.ReceiptFileUrl ?? string.Empty,
            IssuedAt: receipt.IssuedAt,
            WinnerName: receipt.WinnerName ?? string.Empty,
            NINMasked: receipt.NINMasked);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetReceiptUrlEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/receipts/{receiptNumber}", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("GetReceiptUrl")
           .WithSummary("Get the download URL for a tax receipt by receipt number")
           .WithTags("Receipts")
           .Produces<ApiResponse<GetReceiptUrlResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(
        string receiptNumber,
        GetReceiptUrlHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(receiptNumber, ct);

        return result is null
            ? Results.NotFound(ApiResponse.Fail<GetReceiptUrlResponse>(
                "NOT_FOUND", $"Receipt '{receiptNumber}' not found."))
            : Results.Ok(ApiResponse.Ok(result));
    }
}
