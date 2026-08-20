using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using CsvHelper.Configuration.Attributes;
using FluentValidation;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Persistence;
using OfficeOpenXml;

namespace GWTP.Api.Features.Payments;

// ─── Response ─────────────────────────────────────────────────────────────────

public record UploadBulkPaymentsResponse(
    Guid BatchId,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    string Status,
    string ErrorReportUrl);

// ─── Parsed row (internal) ────────────────────────────────────────────────────

internal sealed class BulkCsvRow
{
    [Name("operator_ref")] public string OperatorRef { get; set; } = "";
    [Name("nin")] public string NIN { get; set; } = "";
    [Name("email")] public string Email { get; set; } = "";
    [Name("gross_winnings")] public decimal GrossWinnings { get; set; }
    [Name("deductible_stake")] public decimal DeductibleStake { get; set; }
    [Name("losses_incurred")] public decimal LossesIncurred { get; set; }
    [Name("account_number")] public string AccountNumber { get; set; } = "";
    [Name("bank_code")] public string BankCode { get; set; } = "";
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class UploadBulkPaymentsHandler(
    AppDbContext db,
    ITenantContext tenant,
    ILogger<UploadBulkPaymentsHandler> logger)
{
    public async Task<UploadBulkPaymentsResponse> Handle(IFormFile file, CancellationToken ct)
    {
        var stateId = tenant.StateId;
        var operatorId = tenant.OperatorId
            ?? throw new InvalidOperationException("Operator context is required.");

        var parsed = await ParseFileAsync(file);

        var batch = new BulkPaymentBatch
        {
            Id = Guid.NewGuid(),
            StateId = stateId,
            OperatorId = operatorId,
            Status = BatchStatus.Validating,
            TotalRows = parsed.Count,
            OriginalFileName = file.FileName,
            CreatedAt = DateTime.UtcNow
        };

        db.BulkPaymentBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        // Validate rows and track OperatorRefs within this batch
        var seenRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int validCount = 0, invalidCount = 0;

        var rows = new List<BulkPaymentRow>(parsed.Count);
        foreach (var (data, rowNum) in parsed.Select((d, i) => (d, i + 1)))
        {
            var error = ValidateRow(data, seenRefs);
            var rowStatus = error is null ? BulkRowStatus.Valid : BulkRowStatus.Invalid;

            if (error is null)
            {
                validCount++;
                seenRefs.Add(data.OperatorRef);
            }
            else
            {
                invalidCount++;
            }

            rows.Add(new BulkPaymentRow
            {
                Id = Guid.NewGuid(),
                BatchId = batch.Id,
                StateId = stateId,
                RowNumber = rowNum,
                NIN = data.NIN,
                OperatorRef = data.OperatorRef,
                Email = data.Email,
                GrossWinnings = data.GrossWinnings,
                DeductibleStake = data.DeductibleStake,
                LossesIncurred = data.LossesIncurred,
                AccountNumber = data.AccountNumber,
                BankCode = data.BankCode,
                Status = rowStatus,
                ErrorMessage = error,
                CreatedAt = DateTime.UtcNow
            });
        }

        db.BulkPaymentRows.AddRange(rows);

        batch.ValidRows = validCount;
        batch.InvalidRows = invalidCount;
        batch.Status = BatchStatus.AwaitingConfirmation;

        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Bulk batch {BatchId} uploaded: {Total} rows, {Valid} valid, {Invalid} invalid",
            batch.Id, batch.TotalRows, validCount, invalidCount);

        return new UploadBulkPaymentsResponse(
            BatchId: batch.Id,
            TotalRows: batch.TotalRows,
            ValidRows: validCount,
            InvalidRows: invalidCount,
            Status: batch.Status.ToString(),
            ErrorReportUrl: $"/api/v1/payments/bulk/{batch.Id}/errors");
    }

    private static string? ValidateRow(BulkCsvRow row, HashSet<string> seenRefs)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(row.OperatorRef))
            errors.Add("operator_ref is required");
        else if (row.OperatorRef.Length > 100)
            errors.Add("operator_ref exceeds 100 characters");
        else if (seenRefs.Contains(row.OperatorRef))
            errors.Add($"duplicate operator_ref '{row.OperatorRef}' in this batch");

        if (string.IsNullOrWhiteSpace(row.NIN) || row.NIN.Length != 11
            || !row.NIN.All(char.IsDigit))
            errors.Add("nin must be exactly 11 digits");

        if (string.IsNullOrWhiteSpace(row.Email)
            || !row.Email.Contains('@'))
            errors.Add("email is invalid");

        if (row.GrossWinnings <= 0)
            errors.Add("gross_winnings must be greater than 0");

        if (row.DeductibleStake < 0)
            errors.Add("deductible_stake must be >= 0");

        if (row.LossesIncurred < 0)
            errors.Add("losses_incurred must be >= 0");

        if (string.IsNullOrWhiteSpace(row.AccountNumber))
            errors.Add("account_number is required");

        if (string.IsNullOrWhiteSpace(row.BankCode))
            errors.Add("bank_code is required");

        return errors.Count > 0 ? string.Join("; ", errors) : null;
    }

    private static async Task<List<BulkCsvRow>> ParseFileAsync(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (ext == ".xlsx")
            return ParseXlsx(file);

        return await ParseCsvAsync(file);
    }

    private static async Task<List<BulkCsvRow>> ParseCsvAsync(IFormFile file)
    {
        using var reader = new StreamReader(file.OpenReadStream());
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HeaderValidated = null,
            MissingFieldFound = null
        });

        var rows = new List<BulkCsvRow>();
        await foreach (var record in csv.GetRecordsAsync<BulkCsvRow>())
            rows.Add(record);

        return rows;
    }

    private static List<BulkCsvRow> ParseXlsx(IFormFile file)
    {
        using var package = new ExcelPackage(file.OpenReadStream());
        var ws = package.Workbook.Worksheets[0];

        // Map header row → column indices
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int col = 1; col <= ws.Dimension.Columns; col++)
        {
            var header = ws.Cells[1, col].Text.Trim();
            if (!string.IsNullOrWhiteSpace(header))
                headers[header] = col;
        }

        int Col(string name) => headers.TryGetValue(name, out var c) ? c : -1;
        string Cell(int row, int col) => col < 1 ? "" : ws.Cells[row, col].Text.Trim();
        decimal Dec(int row, int col) => decimal.TryParse(Cell(row, col), out var v) ? v : 0;

        var rows = new List<BulkCsvRow>();
        for (int r = 2; r <= ws.Dimension.Rows; r++)
        {
            // Skip entirely blank rows
            if (ws.Cells[r, 1, r, ws.Dimension.Columns].All(c => string.IsNullOrWhiteSpace(c.Text)))
                continue;

            rows.Add(new BulkCsvRow
            {
                OperatorRef = Cell(r, Col("operator_ref")),
                NIN = Cell(r, Col("nin")),
                Email = Cell(r, Col("email")),
                GrossWinnings = Dec(r, Col("gross_winnings")),
                DeductibleStake = Dec(r, Col("deductible_stake")),
                LossesIncurred = Dec(r, Col("losses_incurred")),
                AccountNumber = Cell(r, Col("account_number")),
                BankCode = Cell(r, Col("bank_code"))
            });
        }

        return rows;
    }
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class UploadBulkPaymentsEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/payments/bulk", Handle)
           .RequireAuthorization("OperatorPolicy")
           .DisableAntiforgery()
           .WithName("UploadBulkPayments")
           .WithSummary("Upload a CSV or XLSX file of bulk payment requests for validation")
           .WithTags("Payments")
           .Produces<ApiResponse<UploadBulkPaymentsResponse>>(StatusCodes.Status201Created)
           .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

    private static async Task<IResult> Handle(
        IFormFile file,
        UploadBulkPaymentsHandler handler,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return Results.BadRequest(ApiResponse.Fail<UploadBulkPaymentsResponse>(
                "INVALID_FILE", "A non-empty file is required."));

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".csv" or ".xlsx"))
            return Results.BadRequest(ApiResponse.Fail<UploadBulkPaymentsResponse>(
                "INVALID_FILE", "Only .csv and .xlsx files are supported."));

        try
        {
            var result = await handler.Handle(file, ct);
            return Results.Created($"/api/v1/payments/bulk/{result.BatchId}/status",
                ApiResponse.Ok(result, $"Batch uploaded: {result.ValidRows} valid, {result.InvalidRows} invalid rows."));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse.Fail<UploadBulkPaymentsResponse>(
                "UPLOAD_ERROR", ex.Message));
        }
    }
}
