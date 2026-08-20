using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Reports;

// ─── Response ─────────────────────────────────────────────────────────────────

public record DailyReportResponse(
    DateOnly Date,
    int TotalPayments,
    int SuccessfulPayments,
    int FailedPayments,
    int NoTaxDuePayments,
    decimal TotalGrossWinnings,
    decimal TotalWithholdingTax,
    decimal TotalWinnerPayout,
    decimal TotalGovernmentShare,
    decimal TotalPlatformShare);

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class GetDailyReportHandler(AppDbContext db, ITenantContext tenant)
{
    public async Task<DailyReportResponse> Handle(
        DateOnly date,
        Guid? filterStateId,
        CancellationToken ct)
    {
        var start = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = start.AddDays(1);

        var query = db.PaymentRequests.Where(p => p.CreatedAt >= start && p.CreatedAt < end);

        // SuperAdmin may filter to a specific state
        if (tenant.Role == "SuperAdmin" && filterStateId.HasValue)
            query = query.Where(p => p.StateId == filterStateId.Value);

        var rows = await query
            .Select(p => new
            {
                p.Status,
                p.GrossWinnings,
                p.WithholdingTaxAmount,
                p.WinnerNetPayout,
                p.GovernmentShare,
                p.PlatformShare
            })
            .ToListAsync(ct);

        return new DailyReportResponse(
            Date: date,
            TotalPayments: rows.Count,
            SuccessfulPayments: rows.Count(r => r.Status == PaymentStatus.Completed),
            FailedPayments: rows.Count(r => r.Status is PaymentStatus.Failed or PaymentStatus.GatewayFailed),
            NoTaxDuePayments: rows.Count(r => r.Status == PaymentStatus.NoTaxDue),
            TotalGrossWinnings: rows.Sum(r => r.GrossWinnings),
            TotalWithholdingTax: rows.Sum(r => r.WithholdingTaxAmount),
            TotalWinnerPayout: rows.Sum(r => r.WinnerNetPayout),
            TotalGovernmentShare: rows.Sum(r => r.GovernmentShare),
            TotalPlatformShare: rows.Sum(r => r.PlatformShare));
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class GetDailyReportEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/reports/daily", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetDailyReport")
           .WithSummary("Aggregate payment report for a given calendar day")
           .WithTags("Reports")
           .Produces<ApiResponse<DailyReportResponse>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetDailyReportHandler handler,
        CancellationToken ct,
        string? date = null,
        Guid? stateId = null)
    {
        var reportDate = DateOnly.TryParse(date, out var d) ? d : DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await handler.Handle(reportDate, stateId, ct);
        return Results.Ok(ApiResponse.Ok(result));
    }
}
