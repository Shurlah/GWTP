using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Payments;

// ─── Response ─────────────────────────────────────────────────────────────────

public record GetPaymentStatusResponse(
    Guid PaymentId,
    string OperatorRef,
    string Status,
    decimal GrossWinnings,
    decimal NetWinnings,
    decimal TaxRate,
    decimal WithholdingTaxAmount,
    decimal WinnerNetPayout,
    decimal GovernmentShare,
    decimal PlatformShare,
    bool TaxApplied,
    string? GatewayUsed,
    string? GatewayReference,
    string? GameType,
    DateTime CreatedAt,
    DateTime? CompletedAt);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetPaymentStatusHandler(
    AppDbContext db,
    ITenantContext tenant)
{
    public async Task<GetPaymentStatusResponse?> Handle(string operatorRef, CancellationToken ct)
    {
        var operatorId = tenant.OperatorId;

        var p = await db.PaymentRequests
            .FirstOrDefaultAsync(x =>
                x.OperatorRef == operatorRef &&
                (operatorId == null || x.OperatorId == operatorId), ct);

        if (p is null) return null;

        return new GetPaymentStatusResponse(
            PaymentId: p.Id,
            OperatorRef: p.OperatorRef,
            Status: p.Status.ToString(),
            GrossWinnings: p.GrossWinnings,
            NetWinnings: p.NetWinnings,
            TaxRate: p.TaxRate,
            WithholdingTaxAmount: p.WithholdingTaxAmount,
            WinnerNetPayout: p.WinnerNetPayout,
            GovernmentShare: p.GovernmentShare,
            PlatformShare: p.PlatformShare,
            TaxApplied: p.WithholdingTaxAmount > 0,
            GatewayUsed: p.GatewayUsed?.ToString(),
            GatewayReference: p.GatewayReference,
            GameType: p.GameType,
            CreatedAt: p.CreatedAt,
            CompletedAt: p.CompletedAt);
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetPaymentStatusEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/payments/{operatorRef}/status", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("GetPaymentStatus")
           .WithSummary("Get the status and tax breakdown of a payment by operator reference")
           .WithTags("Payments")
           .Produces<ApiResponse<GetPaymentStatusResponse>>(StatusCodes.Status200OK)
           .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(
        string operatorRef,
        GetPaymentStatusHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(operatorRef, ct);

        return result is null
            ? Results.NotFound(ApiResponse.Fail<GetPaymentStatusResponse>(
                "NOT_FOUND", $"Payment '{operatorRef}' not found."))
            : Results.Ok(ApiResponse.Ok(result));
    }
}
