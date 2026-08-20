using FluentValidation;
using GWTP.Api.Common.Constants;
using GWTP.Api.Common.Models;
using GWTP.Api.Domain.Entities;
using GWTP.Api.Domain.Enums;
using GWTP.Api.Infrastructure.Identity;
using GWTP.Api.Infrastructure.MultiTenancy;
using GWTP.Api.Infrastructure.Notifications;
using GWTP.Api.Infrastructure.Payments;
using GWTP.Api.Infrastructure.Persistence;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace GWTP.Api.Features.Payments;

// ─── Request ──────────────────────────────────────────────────────────────────

public record ProcessSinglePaymentRequest(
    string OperatorRef,
    string NIN,
    string WinnerEmail,
    string WinnerAccountNumber,
    string WinnerBankCode,
    decimal GrossWinnings,
    decimal DeductibleStake,
    decimal LossesIncurred,
    string? GameType);

// ─── Response ─────────────────────────────────────────────────────────────────

public record ProcessSinglePaymentResponse(
    Guid PaymentId,
    string OperatorRef,
    decimal GrossWinnings,
    decimal NetWinnings,
    decimal TaxRate,
    decimal WithholdingTaxAmount,
    decimal WinnerNetPayout,
    decimal GovernmentShare,
    decimal PlatformShare,
    string GatewayUsed,
    string GatewayReference,
    string Status,
    bool TaxApplied);

// ─── Validator ────────────────────────────────────────────────────────────────

public sealed class ProcessSinglePaymentValidator : AbstractValidator<ProcessSinglePaymentRequest>
{
    public ProcessSinglePaymentValidator()
    {
        RuleFor(x => x.OperatorRef).NotEmpty().MaximumLength(100);
        RuleFor(x => x.NIN).NotEmpty().Length(11).Matches("^[0-9]{11}$")
            .WithMessage("NIN must be exactly 11 digits.");
        RuleFor(x => x.WinnerEmail).NotEmpty().EmailAddress().MaximumLength(255);
        RuleFor(x => x.WinnerAccountNumber).NotEmpty().MaximumLength(20);
        RuleFor(x => x.WinnerBankCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.GrossWinnings).GreaterThan(0);
        RuleFor(x => x.DeductibleStake).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LossesIncurred).GreaterThanOrEqualTo(0);
        RuleFor(x => x.GameType).MaximumLength(100);
    }
}

// ─── Handler ──────────────────────────────────────────────────────────────────

internal sealed class ProcessSinglePaymentHandler(
    AppDbContext db,
    ITenantContext tenant,
    NINResolutionService ninService,
    PaymentGatewayOrchestrator orchestrator,
    IBackgroundJobClient jobs,
    ILogger<ProcessSinglePaymentHandler> logger)
{
    public async Task<ProcessSinglePaymentResponse> Handle(
        ProcessSinglePaymentRequest request,
        CancellationToken ct)
    {
        var stateId = tenant.StateId;
        var operatorId = tenant.OperatorId
            ?? throw new InvalidOperationException("Operator context is required.");

        // 1. Idempotency check
        var duplicate = await db.PaymentRequests
            .AnyAsync(p => p.OperatorId == operatorId && p.OperatorRef == request.OperatorRef, ct);

        if (duplicate)
            throw new DuplicateOperatorRefException(request.OperatorRef);

        // 2. Resolve NIN identity
        var identity = await ninService.ResolveAsync(
            request.NIN, stateId, requestId: null, batchId: null, ct);

        // 3. Tax calculation
        var tax = TaxCalculator.Calculate(
            request.GrossWinnings,
            request.DeductibleStake,
            request.LossesIncurred,
            identity.ResidencyStatus);

        // 4. Look up active banking config for split routing
        var banking = await db.StateBankingConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.StateId == stateId && c.IsActive, ct);

        if (banking is null)
            throw new InvalidOperationException(
                "No active banking configuration found for this state. Contact your state admin.");

        // 5. Build split shares
        decimal govShare = 0, platformShare = 0;
        if (tax.TaxApplied)
        {
            govShare = Math.Round(tax.TaxAmount * banking.GovernmentSplitPercent / 100, 2,
                MidpointRounding.AwayFromZero);
            platformShare = tax.TaxAmount - govShare;
        }

        var internalRef = $"gwtp_{Guid.NewGuid():N}";

        // 6. Execute payment (skip if no tax due)
        PaymentResult? gatewayResult = null;
        var status = PaymentStatus.NoTaxDue;
        GatewayProvider? gatewayUsed = null;

        if (tax.TaxApplied)
        {
            var splitRequest = new SplitPaymentRequest(
                OperatorRef: request.OperatorRef,
                InternalReference: internalRef,
                WinnerEmail: request.WinnerEmail,
                WinnerAccountNumber: request.WinnerAccountNumber,
                WinnerBankCode: request.WinnerBankCode,
                TotalAmount: request.GrossWinnings,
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

        // 7. Persist payment record
        var payment = new PaymentRequest
        {
            Id = Guid.NewGuid(),
            StateId = stateId,
            OperatorId = operatorId,
            OperatorRef = request.OperatorRef,
            NIN = request.NIN,
            WinnerEmail = request.WinnerEmail,
            WinnerAccountNumber = request.WinnerAccountNumber,
            WinnerBankCode = request.WinnerBankCode,
            GrossWinnings = tax.GrossWinnings,
            DeductibleStake = tax.DeductibleStake,
            LossesIncurred = tax.LossesIncurred,
            NetWinnings = tax.NetWinnings,
            TaxRate = tax.TaxRate,
            WithholdingTaxAmount = tax.TaxAmount,
            WinnerNetPayout = tax.WinnerNetPayout,
            GovernmentShare = govShare,
            PlatformShare = platformShare,
            GameType = request.GameType,
            Status = status,
            GatewayUsed = gatewayUsed,
            GatewayReference = gatewayResult?.GatewayReference,
            CreatedAt = DateTime.UtcNow,
            CompletedAt = tax.TaxApplied ? DateTime.UtcNow : null
        };

        db.PaymentRequests.Add(payment);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Payment processed: PaymentId={PaymentId} OperatorRef={OperatorRef} Tax={TaxAmount} Status={Status}",
            payment.Id, payment.OperatorRef, payment.WithholdingTaxAmount, payment.Status);

        // 8. Enqueue receipt and notification jobs
        if (tax.TaxApplied)
        {
            jobs.Enqueue<ReceiptJobService>(
                AppConstants.Queues.Receipts,
                s => s.GenerateReceiptAsync(payment.Id));
        }

        return new ProcessSinglePaymentResponse(
            PaymentId: payment.Id,
            OperatorRef: payment.OperatorRef,
            GrossWinnings: payment.GrossWinnings,
            NetWinnings: payment.NetWinnings,
            TaxRate: payment.TaxRate,
            WithholdingTaxAmount: payment.WithholdingTaxAmount,
            WinnerNetPayout: payment.WinnerNetPayout,
            GovernmentShare: payment.GovernmentShare,
            PlatformShare: payment.PlatformShare,
            GatewayUsed: gatewayResult?.GatewayUsed ?? "N/A",
            GatewayReference: payment.GatewayReference ?? string.Empty,
            Status: payment.Status.ToString(),
            TaxApplied: tax.TaxApplied);
    }
}

public sealed class DuplicateOperatorRefException(string operatorRef)
    : Exception($"A payment with operator ref '{operatorRef}' already exists.")
{
    public string OperatorRef { get; } = operatorRef;
}

// ─── Endpoint ─────────────────────────────────────────────────────────────────

public static class ProcessSinglePaymentEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/payments/process", Handle)
           .RequireAuthorization("OperatorPolicy")
           .WithName("ProcessSinglePayment")
           .WithSummary("Submit a single withholding tax payment for a game win")
           .WithTags("Payments")
           .Produces<ApiResponse<ProcessSinglePaymentResponse>>(StatusCodes.Status201Created)
           .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
           .Produces<ApiResponse<object>>(StatusCodes.Status409Conflict)
           .Produces<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)
           .Produces<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(
        ProcessSinglePaymentRequest request,
        ProcessSinglePaymentHandler handler,
        ProcessSinglePaymentValidator validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Results.BadRequest(ApiResponse.ValidationFail<ProcessSinglePaymentResponse>(
                validation.ToDictionary()));

        try
        {
            var result = await handler.Handle(request, ct);
            return Results.Created($"/api/v1/payments/{result.OperatorRef}/status",
                ApiResponse.Ok(result));
        }
        catch (DuplicateOperatorRefException ex)
        {
            return Results.Conflict(
                ApiResponse.Fail<ProcessSinglePaymentResponse>("DUPLICATE_REF", ex.Message));
        }
        catch (NINResolutionFailedException ex)
        {
            return Results.UnprocessableEntity(
                ApiResponse.Fail<ProcessSinglePaymentResponse>("NIN_RESOLUTION_FAILED",
                    $"NIN resolution failed. Failure ID: {ex.FailureId}"));
        }
        catch (AllGatewaysFailedException ex)
        {
            return Results.Json(
                ApiResponse.Fail<ProcessSinglePaymentResponse>("ALL_GATEWAYS_FAILED", ex.Message),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (InvalidOperationException ex)
        {
            return Results.UnprocessableEntity(
                ApiResponse.Fail<ProcessSinglePaymentResponse>("CONFIGURATION_ERROR", ex.Message));
        }
    }
}
