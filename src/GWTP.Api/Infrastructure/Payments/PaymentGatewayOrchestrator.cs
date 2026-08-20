using Microsoft.Extensions.Caching.Memory;

namespace GWTP.Api.Infrastructure.Payments;

public class PaymentGatewayOrchestrator(
    PaystackGateway paystack,
    FlutterwaveGateway flutterwave,
    IMemoryCache cache,
    ILogger<PaymentGatewayOrchestrator> logger)
{
    private const int FailureThreshold = 5;
    private static readonly TimeSpan DegradationWindow = TimeSpan.FromMinutes(5);

    public async Task<PaymentResult> ExecuteSplitAsync(
        SplitPaymentRequest request,
        CancellationToken ct)
    {
        if (!IsCircuitOpen("Paystack"))
        {
            try
            {
                var result = await paystack.ProcessSplitAsync(request, ct);
                ResetFailures("Paystack");
                return result;
            }
            catch (GatewayUnavailableException ex)
            {
                logger.LogWarning("Paystack unavailable for {OperatorRef}, trying Flutterwave: {Detail}",
                    request.OperatorRef, ex.Message);
                RecordFailure("Paystack");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Paystack timed out for {OperatorRef}, trying Flutterwave",
                    request.OperatorRef);
                RecordFailure("Paystack");
            }
        }
        else
        {
            logger.LogWarning("Paystack circuit open — routing directly to Flutterwave for {OperatorRef}",
                request.OperatorRef);
        }

        if (!IsCircuitOpen("Flutterwave"))
        {
            try
            {
                var result = await flutterwave.ProcessSplitAsync(request, ct);
                ResetFailures("Flutterwave");
                return result;
            }
            catch (GatewayUnavailableException ex)
            {
                logger.LogError("Flutterwave also unavailable for {OperatorRef}: {Detail}",
                    request.OperatorRef, ex.Message);
                RecordFailure("Flutterwave");
            }
        }
        else
        {
            logger.LogWarning("Flutterwave circuit open for {OperatorRef}", request.OperatorRef);
        }

        throw new AllGatewaysFailedException(request.OperatorRef);
    }

    public (bool PaystackDegraded, bool FlutterwaveDegraded) GetCircuitStatus() =>
        (IsCircuitOpen("Paystack"), IsCircuitOpen("Flutterwave"));

    private bool IsCircuitOpen(string gateway) =>
        cache.TryGetValue<bool>($"circuit:{gateway}:open", out var open) && open;

    private void RecordFailure(string gateway)
    {
        var key = $"circuit:{gateway}:failures";
        var count = (cache.TryGetValue<int>(key, out var c) ? c : 0) + 1;
        cache.Set(key, count, TimeSpan.FromMinutes(10));

        if (count >= FailureThreshold)
        {
            cache.Set($"circuit:{gateway}:open", true, DegradationWindow);
            logger.LogWarning("Circuit breaker OPEN for {Gateway} after {Count} consecutive failures",
                gateway, count);
        }
    }

    private void ResetFailures(string gateway)
    {
        cache.Remove($"circuit:{gateway}:failures");
        cache.Remove($"circuit:{gateway}:open");
    }
}

public sealed class AllGatewaysFailedException(string operatorRef)
    : Exception($"All payment gateways failed for operator ref '{operatorRef}'")
{
    public string OperatorRef { get; } = operatorRef;
}
