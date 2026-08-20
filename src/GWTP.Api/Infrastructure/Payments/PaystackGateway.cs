using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace GWTP.Api.Infrastructure.Payments;

public class PaystackGateway(IHttpClientFactory httpFactory, ILogger<PaystackGateway> logger)
{
    public string Name => "Paystack";

    public async Task<string> CreateSubAccountAsync(
        string businessName,
        string bankCode,
        string accountNumber,
        decimal percentageCharge,
        CancellationToken ct)
    {
        var http = httpFactory.CreateClient("Paystack");

        var payload = new
        {
            business_name = businessName,
            bank_code = bankCode,
            account_number = accountNumber,
            percentage_charge = (int)percentageCharge
        };

        var response = await http.PostAsJsonAsync("/subaccount", payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Paystack CreateSubAccount failed: {Body}", body);
            throw new InvalidOperationException($"Paystack sub-account creation failed: {response.StatusCode}");
        }

        var result = await response.Content.ReadFromJsonAsync<PaystackSubAccountResponse>(ct);
        return result?.Data?.SubAccountCode
            ?? throw new InvalidOperationException("Paystack returned no subaccount_code");
    }

    public async Task<PaymentResult> ProcessSplitAsync(
        SplitPaymentRequest request,
        CancellationToken ct)
    {
        var http = httpFactory.CreateClient("Paystack");

        var totalKobo = (long)(request.TotalAmount * 100);
        var govKobo = (long)(request.GovernmentAmount * 100);

        var payload = new
        {
            reference = request.InternalReference,
            amount = totalKobo,
            email = request.WinnerEmail,
            currency = "NGN",
            split = new
            {
                type = "flat",
                bearer_type = "subaccount",
                subaccounts = new[]
                {
                    new { subaccount = request.GovernmentSubAccount, share = govKobo }
                }
            },
            metadata = new
            {
                receipt_number = request.ReceiptNumber,
                operator_ref = request.OperatorRef
            }
        };

        var response = await http.PostAsJsonAsync("/transaction/initialize", payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Paystack ProcessSplit failed for {OperatorRef}: {Body}",
                request.OperatorRef, body);
            throw new GatewayUnavailableException("Paystack", body);
        }

        var result = await response.Content.ReadFromJsonAsync<PaystackInitResponse>(ct);
        return new PaymentResult
        {
            GatewayReference = result!.Data.Reference,
            GatewayUsed = "Paystack",
            Success = result.Status
        };
    }

    private sealed record PaystackSubAccountResponse(
        [property: JsonPropertyName("status")] bool Status,
        [property: JsonPropertyName("data")] PaystackSubAccountData? Data);

    private sealed record PaystackSubAccountData(
        [property: JsonPropertyName("subaccount_code")] string SubAccountCode);

    private sealed record PaystackInitResponse(
        [property: JsonPropertyName("status")] bool Status,
        [property: JsonPropertyName("data")] PaystackInitData Data);

    private sealed record PaystackInitData(
        [property: JsonPropertyName("reference")] string Reference);
}

public sealed record SplitPaymentRequest(
    string OperatorRef,
    string InternalReference,
    string WinnerEmail,
    string WinnerAccountNumber,
    string WinnerBankCode,
    decimal TotalAmount,
    decimal GovernmentAmount,
    decimal PlatformAmount,
    decimal WinnerNetPayout,
    string GovernmentSubAccount,
    string? ReceiptNumber);

public sealed record PaymentResult
{
    public required string GatewayReference { get; init; }
    public required string GatewayUsed { get; init; }
    public required bool Success { get; init; }
}

public sealed class GatewayUnavailableException(string gateway, string detail)
    : Exception($"Payment gateway '{gateway}' unavailable: {detail}")
{
    public string Gateway { get; } = gateway;
}
