using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Reports;

// ─── Response ─────────────────────────────────────────────────────────────────

public record MonthlyReportResponse(
    int Year,
    int Month,
    string MonthName,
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

internal sealed class GetMonthlyReportHandler(AppDbContext db, ITenantContext tenant)
{
    public async Task<MonthlyReportResponse> Handle(
        int year,
        int month,
        Guid? filterStateId,
        CancellationToken ct)
    {
        var start = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddMonths(1);

        var query = db.PaymentRequests.Where(p => p.CreatedAt >= start && p.CreatedAt < end);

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

        return new MonthlyReportResponse(
            Year: year,
            Month: month,
            MonthName: new DateTime(year, month, 1).ToString("MMMM yyyy"),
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

public static class GetMonthlyReportEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/reports/monthly", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetMonthlyReport")
           .WithSummary("Aggregate payment report for a calendar month (format: ?month=2025-01)")
           .WithTags("Reports")
           .Produces<ApiResponse<MonthlyReportResponse>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetMonthlyReportHandler handler,
        CancellationToken ct,
        string? month = null,
        Guid? stateId = null)
    {
        int year, m;
        if (!string.IsNullOrWhiteSpace(month)
            && month.Length == 7
            && int.TryParse(month[..4], out year)
            && int.TryParse(month[5..], out m)
            && m is >= 1 and <= 12)
        {
            // valid
        }
        else
        {
            year = DateTime.UtcNow.Year;
            m = DateTime.UtcNow.Month;
        }

        var result = await handler.Handle(year, m, stateId, ct);
        return Results.Ok(ApiResponse.Ok(result));
    }
}
