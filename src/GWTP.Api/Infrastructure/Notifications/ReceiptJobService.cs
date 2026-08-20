using System.Data;
using GWTP.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using GWTP.Api.Domain.Entities;

namespace GWTP.Api.Infrastructure.Notifications;

public class ReceiptJobService(
    AppDbContext db,
    ReceiptPdfGenerator pdfGenerator,
    BlobStorageService blobStorage,
    EmailService emailService,
    ILogger<ReceiptJobService> logger)
{
    public async Task GenerateReceiptAsync(Guid paymentId)
    {
        var ct = CancellationToken.None;

        // Skip if receipt already exists (idempotent)
        var existing = await db.TaxReceipts
            .AnyAsync(r => r.RequestId == paymentId, ct);
        if (existing)
        {
            logger.LogInformation("Receipt already exists for PaymentId={PaymentId}, skipping", paymentId);
            return;
        }

        var payment = await db.PaymentRequests
            .IgnoreQueryFilters()
            .Include(p => p.State)
            .Include(p => p.Operator)
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct);

        if (payment is null)
        {
            logger.LogError("Receipt job: PaymentId={PaymentId} not found", paymentId);
            return;
        }

        var banking = await db.StateBankingConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.StateId == payment.StateId && c.IsActive, ct);

        var identity = await db.PlayerIdentities
            .FirstOrDefaultAsync(p => p.NIN == payment.NIN, ct);

        // Generate receipt number with atomic sequence increment
        var receiptNumber = await AllocateReceiptNumberAsync(payment.State, ct);

        // Generate PDF
        var pdfData = new ReceiptPdfData(
            ReceiptNumber: receiptNumber,
            WinnerName: identity?.FullName ?? "Winner",
            MaskedNIN: MaskNin(payment.NIN),
            WinnerEmail: payment.WinnerEmail,
            GrossWinnings: payment.GrossWinnings,
            TaxRate: payment.TaxRate,
            WithholdingTax: payment.WithholdingTaxAmount,
            NetPayout: payment.WinnerNetPayout,
            TaxAuthorityName: banking?.IrsName ?? $"{payment.State.StateName} IRS",
            OperatorName: payment.Operator.OperatorName,
            StateCode: payment.State.StateCode,
            IssuedAt: DateTime.UtcNow);

        byte[] pdfBytes;
        try
        {
            pdfBytes = pdfGenerator.Generate(pdfData);
        }
        catch (Exception ex)
        {
            logger.LogError("PDF generation failed for {PaymentId}: {Error}", paymentId, ex.Message);
            throw;
        }

        // Upload to blob storage
        var publicId = $"{payment.State.StateCode}_{receiptNumber.Replace("/", "_")}";
        string receiptUrl;
        try
        {
            receiptUrl = await blobStorage.UploadPdfAsync(pdfBytes, publicId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError("Blob upload failed for {ReceiptNumber}: {Error}", receiptNumber, ex.Message);
            throw;
        }

        // Persist TaxReceipt
        var receipt = new TaxReceipt
        {
            Id = Guid.NewGuid(),
            StateId = payment.StateId,
            RequestId = payment.Id,
            ReceiptNumber = receiptNumber,
            WinnerName = identity?.FullName,
            NINMasked = MaskNin(payment.NIN),
            WinnerEmail = payment.WinnerEmail,
            GrossWinnings = payment.GrossWinnings,
            WithholdingTax = payment.WithholdingTaxAmount,
            NetPayout = payment.WinnerNetPayout,
            TaxAuthorityName = banking?.IrsName ?? $"{payment.State.StateName} IRS",
            OperatorName = payment.Operator.OperatorName,
            ReceiptFileUrl = receiptUrl,
            IssuedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        db.TaxReceipts.Add(receipt);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Receipt {ReceiptNumber} created for PaymentId={PaymentId}",
            receiptNumber, paymentId);

        // Send email
        try
        {
            await emailService.SendReceiptEmailAsync(
                payment.WinnerEmail,
                identity?.FullName ?? "Winner",
                receiptNumber,
                receiptUrl,
                ct);
            receipt.EmailSent = true;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Email failed for {ReceiptNumber}: {Error}", receiptNumber, ex.Message);
            // Non-fatal — receipt exists, email can be retried
        }
    }

    private async Task<string> AllocateReceiptNumberAsync(State state, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Re-fetch state inside transaction for lock
            var s = await db.States
                .IgnoreQueryFilters()
                .FirstAsync(x => x.Id == state.Id, ct);

            var year = DateTime.UtcNow.Year;
            if (s.CurrentReceiptYear != year)
            {
                s.CurrentReceiptYear = year;
                s.CurrentReceiptSequence = 0;
            }
            s.CurrentReceiptSequence++;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return $"WHT/{s.StateCode}/{year}/{s.CurrentReceiptSequence:D8}";
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static string MaskNin(string nin) =>
        nin.Length >= 5 ? nin[..3] + "****" + nin[^2..] : "***";
}
