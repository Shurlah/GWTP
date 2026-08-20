using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Reports;

// ─── Response ─────────────────────────────────────────────────────────────────

public record WeeklyReportResponse(
    DateOnly WeekStart,
    DateOnly WeekEnd,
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

internal sealed class GetWeeklyReportHandler(AppDbContext db, ITenantContext tenant)
{
    public async Task<WeeklyReportResponse> Handle(
        DateOnly weekStart,
        Guid? filterStateId,
        CancellationToken ct)
    {
        // Snap to Monday of the given week
        var monday = weekStart.AddDays(-(int)weekStart.DayOfWeek == 0 ? 6 : (int)weekStart.DayOfWeek - 1);
        var sunday = monday.AddDays(7);

        var start = monday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = sunday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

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

        return new WeeklyReportResponse(
            WeekStart: monday,
            WeekEnd: sunday.AddDays(-1),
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

public static class GetWeeklyReportEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/reports/weekly", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("GetWeeklyReport")
           .WithSummary("Aggregate payment report for the week containing the given date")
           .WithTags("Reports")
           .Produces<ApiResponse<WeeklyReportResponse>>(StatusCodes.Status200OK);

    private static async Task<IResult> Handle(
        GetWeeklyReportHandler handler,
        CancellationToken ct,
        string? week = null,
        Guid? stateId = null)
    {
        var weekStart = DateOnly.TryParse(week, out var d) ? d : DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await handler.Handle(weekStart, stateId, ct);
        return Results.Ok(ApiResponse.Ok(result));
    }
}
