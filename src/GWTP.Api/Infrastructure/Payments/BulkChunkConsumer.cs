using GWTP.Api.Common.Constants;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Identity;
using GWTP.Api.Infrastructure.Notifications;
using GWTP.Api.Infrastructure.Persistence;
using Hangfire;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Infrastructure.Payments;

public sealed class BulkChunkConsumer(
    AppDbContext db,
    NINResolutionService ninService,
    PaymentGatewayOrchestrator orchestrator,
    IBackgroundJobClient jobs,
    ILogger<BulkChunkConsumer> logger) : IConsumer<BulkChunkReadyMessage>
{
    public async Task Consume(ConsumeContext<BulkChunkReadyMessage> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var batch = await db.BulkPaymentBatches
            .FirstOrDefaultAsync(b => b.Id == msg.BatchId, ct);

        if (batch is null)
        {
            logger.LogError("BulkChunkConsumer: batch {BatchId} not found", msg.BatchId);
            return;
        }

        var banking = await db.StateBankingConfigs
            .Where(c => c.StateId == msg.StateId && c.IsActive)
            .FirstOrDefaultAsync(ct);

        var rows = await db.BulkPaymentRows
            .Where(r => msg.RowIds.Contains(r.Id))
            .ToListAsync(ct);

        // Mark all as Processing
        foreach (var row in rows)
            row.Status = BulkRowStatus.Processing;
        await db.SaveChangesAsync(ct);

        int successCount = 0, failedCount = 0;

        foreach (var row in rows)
        {
            try
            {
                await ProcessRowAsync(row, batch.OperatorId, banking, msg.StateId, ct);
                row.Status = BulkRowStatus.Completed;
                successCount++;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    "Bulk row {RowId} OperatorRef={OperatorRef} failed: {Error}",
                    row.Id, row.OperatorRef, ex.Message);
                row.Status = BulkRowStatus.Failed;
                row.ErrorMessage = ex.Message;
                failedCount++;
            }
        }

        await db.SaveChangesAsync(ct);

        // Atomic counter increment — safe under concurrent chunk processing
        await db.BulkPaymentBatches
            .Where(b => b.Id == msg.BatchId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.ProcessedRows, b => b.ProcessedRows + successCount + failedCount)
                .SetProperty(b => b.SuccessRows, b => b.SuccessRows + successCount)
                .SetProperty(b => b.FailedRows, b => b.FailedRows + failedCount),
                ct);

        // Check if all valid rows are now processed
        var updated = await db.BulkPaymentBatches
            .Where(b => b.Id == msg.BatchId)
            .Select(b => new { b.ProcessedRows, b.ValidRows, b.Status, b.SuccessRows, b.FailedRows })
            .FirstAsync(ct);

        if (updated.ProcessedRows >= updated.ValidRows
            && updated.Status == BatchStatus.Processing)
        {
            await db.BulkPaymentBatches
                .Where(b => b.Id == msg.BatchId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BatchStatus.Completed)
                    .SetProperty(b => b.CompletedAt, DateTime.UtcNow),
                    ct);

            logger.LogInformation(
                "Bulk batch {BatchId} completed — {Success} success, {Failed} failed",
                msg.BatchId, updated.SuccessRows, updated.FailedRows);
        }
    }

    private async Task ProcessRowAsync(
        BulkPaymentRow row,
        Guid operatorId,
        StateBankingConfig? banking,
        Guid stateId,
        CancellationToken ct)
    {
        // Idempotency: OperatorRef unique per operator
        var duplicate = await db.PaymentRequests
            .AnyAsync(p => p.OperatorId == operatorId && p.OperatorRef == row.OperatorRef, ct);

        if (duplicate)
            throw new InvalidOperationException($"OperatorRef '{row.OperatorRef}' already processed.");

        var identity = await ninService.ResolveAsync(
            row.NIN, stateId, requestId: null, batchId: row.BatchId, ct);

        var tax = TaxCalculator.Calculate(
            row.GrossWinnings,
            row.DeductibleStake,
            row.LossesIncurred,
            identity.ResidencyStatus);

        if (tax.TaxApplied && banking is null)
            throw new InvalidOperationException("No active banking configuration for this state.");

        decimal govShare = 0, platformShare = 0;
        PaymentResult? gatewayResult = null;
        var status = PaymentStatus.NoTaxDue;
        GatewayProvider? gatewayUsed = null;

        if (tax.TaxApplied)
        {
            govShare = Math.Round(tax.TaxAmount * banking!.GovernmentSplitPercent / 100, 2,
                MidpointRounding.AwayFromZero);
            platformShare = tax.TaxAmount - govShare;

            var splitRequest = new SplitPaymentRequest(
                OperatorRef: row.OperatorRef,
                InternalReference: $"gwtp_{Guid.NewGuid():N}",
                WinnerEmail: row.Email,
                WinnerAccountNumber: row.AccountNumber,
                WinnerBankCode: row.BankCode,
                TotalAmount: row.GrossWinnings,
                GovernmentAmount: govShare,
                PlatformAmount: platformShare,
                WinnerNetPayout: tax.WinnerNetPayout,
                GovernmentSubAccount: banking.PaystackSubAccountCode!,
                ReceiptNumber: null);

            gatewayResult = await orchestrator.ExecuteSplitAsync(splitRequest, ct);
            status = PaymentStatus.Completed;
            gatewayUsed = gatewayResult.GatewayUsed == "Flutterwave"
                ? GatewayProvider.Flutterwave
                : GatewayProvider.Paystack;
        }

        var payment = new PaymentRequest
        {
            Id = Guid.NewGuid(),
            StateId = stateId,
            OperatorId = operatorId,
            OperatorRef = row.OperatorRef,
            NIN = row.NIN,
            WinnerEmail = row.Email,
            WinnerAccountNumber = row.AccountNumber,
            WinnerBankCode = row.BankCode,
            GrossWinnings = tax.GrossWinnings,
            DeductibleStake = tax.DeductibleStake,
            LossesIncurred = tax.LossesIncurred,
            NetWinnings = tax.NetWinnings,
            TaxRate = tax.TaxRate,
            WithholdingTaxAmount = tax.TaxAmount,
            WinnerNetPayout = tax.WinnerNetPayout,
            GovernmentShare = govShare,
            PlatformShare = platformShare,
            Status = status,
            GatewayUsed = gatewayUsed,
            GatewayReference = gatewayResult?.GatewayReference,
            BulkBatchId = row.BatchId,
            CreatedAt = DateTime.UtcNow,
            CompletedAt = tax.TaxApplied ? DateTime.UtcNow : null
        };

        db.PaymentRequests.Add(payment);
        await db.SaveChangesAsync(ct);

        row.RequestId = payment.Id;

        if (tax.TaxApplied)
        {
            jobs.Enqueue<ReceiptJobService>(
                AppConstants.Queues.Receipts,
                s => s.GenerateReceiptAsync(payment.Id));
        }
    }
}
