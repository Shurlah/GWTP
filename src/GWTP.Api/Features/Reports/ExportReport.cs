using System.Globalization;
using CsvHelper;
using GWTP.Api.Common.Models;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;

namespace GWTP.Api.Features.Reports;

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class ExportReportHandler(AppDbContext db, ITenantContext tenant)
{
    public async Task<(Stream Data, string ContentType, string FileName)> Handle(
        DateOnly from,
        DateOnly to,
        string format,
        Guid? filterStateId,
        CancellationToken ct)
    {
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = to.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(1);

        var query = db.PaymentRequests
            .Include(p => p.Operator)
            .Where(p => p.CreatedAt >= start && p.CreatedAt < end);

        if (tenant.Role == "SuperAdmin" && filterStateId.HasValue)
            query = query.Where(p => p.StateId == filterStateId.Value);

        var raw = await query
            .OrderBy(p => p.CreatedAt)
            .Select(p => new
            {
                p.CreatedAt, p.OperatorRef, p.Operator.OperatorName, p.NIN,
                p.WinnerEmail, p.GrossWinnings, p.NetWinnings, p.TaxRate,
                p.WithholdingTaxAmount, p.WinnerNetPayout, p.GovernmentShare,
                p.PlatformShare, p.Status, p.GatewayUsed, p.GameType
            })
            .ToListAsync(ct);

        // NIN masking must happen client-side (EF cannot translate index/range operators)
        var rows = raw.Select(p => new ExportRow(
            p.CreatedAt,
            p.OperatorRef,
            p.OperatorName,
            p.NIN.Length >= 5 ? p.NIN[..3] + "****" + p.NIN[^2..] : "***",
            p.WinnerEmail,
            p.GrossWinnings,
            p.NetWinnings,
            p.TaxRate * 100,
            p.WithholdingTaxAmount,
            p.WinnerNetPayout,
            p.GovernmentShare,
            p.PlatformShare,
            p.Status.ToString(),
            p.GatewayUsed?.ToString() ?? "",
            p.GameType ?? "")).ToList();

        var label = $"{from:yyyyMMdd}_{to:yyyyMMdd}";

        if (format.Equals("xlsx", StringComparison.OrdinalIgnoreCase))
            return BuildXlsx(rows, label);

        return BuildCsv(rows, label);
    }

    private static (Stream, string, string) BuildCsv(List<ExportRow> rows, string label)
    {
        var ms = new MemoryStream();
        using var writer = new StreamWriter(ms, leaveOpen: true);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
        csv.WriteRecords(rows);
        writer.Flush();
        ms.Position = 0;
        return (ms, "text/csv", $"wht_report_{label}.csv");
    }

    private static (Stream, string, string) BuildXlsx(List<ExportRow> rows, string label)
    {
        var ms = new MemoryStream();
        using var package = new ExcelPackage(ms);
        var ws = package.Workbook.Worksheets.Add("WHT Report");

        // Headers
        var headers = new[]
        {
            "Date", "Operator Ref", "Operator", "NIN (Masked)", "Winner Email",
            "Gross Winnings", "Net Winnings", "Tax Rate %", "WHT Amount",
            "Winner Net Payout", "Government Share", "Platform Share",
            "Status", "Gateway Used", "Game Type"
        };
        for (int i = 0; i < headers.Length; i++)
            ws.Cells[1, i + 1].Value = headers[i];

        // Data
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            ws.Cells[r + 2, 1].Value = row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
            ws.Cells[r + 2, 2].Value = row.OperatorRef;
            ws.Cells[r + 2, 3].Value = row.OperatorName;
            ws.Cells[r + 2, 4].Value = row.NINMasked;
            ws.Cells[r + 2, 5].Value = row.WinnerEmail;
            ws.Cells[r + 2, 6].Value = row.GrossWinnings;
            ws.Cells[r + 2, 7].Value = row.NetWinnings;
            ws.Cells[r + 2, 8].Value = row.TaxRatePct;
            ws.Cells[r + 2, 9].Value = row.WithholdingTax;
            ws.Cells[r + 2, 10].Value = row.WinnerNetPayout;
            ws.Cells[r + 2, 11].Value = row.GovernmentShare;
            ws.Cells[r + 2, 12].Value = row.PlatformShare;
            ws.Cells[r + 2, 13].Value = row.Status;
            ws.Cells[r + 2, 14].Value = row.GatewayUsed;
            ws.Cells[r + 2, 15].Value = row.GameType;
        }

        ws.Cells[ws.Dimension.Address].AutoFitColumns();
        package.Save();
        ms.Position = 0;
        return (ms, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"wht_report_{label}.xlsx");
    }

    private record ExportRow(
        DateTime CreatedAt,
        string OperatorRef,
        string OperatorName,
        string NINMasked,
        string WinnerEmail,
        decimal GrossWinnings,
        decimal NetWinnings,
        decimal TaxRatePct,
        decimal WithholdingTax,
        decimal WinnerNetPayout,
        decimal GovernmentShare,
        decimal PlatformShare,
        string Status,
        string GatewayUsed,
        string GameType);
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class ExportReportEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/reports/export", Handle)
           .RequireAuthorization("StateAdminPolicy")
           .WithName("ExportReport")
           .WithSummary("Download WHT payment data as CSV or XLSX for a date range")
           .WithTags("Reports")
           .Produces(StatusCodes.Status200OK, contentType: "text/csv")
           .Produces(StatusCodes.Status200OK,
               contentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
           .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

    private static async Task<IResult> Handle(
        ExportReportHandler handler,
        CancellationToken ct,
        string? from = null,
        string? to = null,
        string format = "csv",
        Guid? stateId = null)
    {
        if (!DateOnly.TryParse(from, out var fromDate))
            fromDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        if (!DateOnly.TryParse(to, out var toDate))
            toDate = DateOnly.FromDateTime(DateTime.UtcNow);

        if (toDate < fromDate)
            return Results.BadRequest(ApiResponse.Fail<object>(
                "INVALID_RANGE", "The 'to' date must be on or after the 'from' date."));

        if (!format.Equals("csv", StringComparison.OrdinalIgnoreCase)
            && !format.Equals("xlsx", StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest(ApiResponse.Fail<object>(
                "INVALID_FORMAT", "Format must be 'csv' or 'xlsx'."));

        var (stream, contentType, fileName) = await handler.Handle(fromDate, toDate, format, stateId, ct);
        return Results.File(stream, contentType, fileName);
    }
}
