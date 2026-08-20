using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace GWTP.Api.Infrastructure.Payments;

public class FlutterwaveGateway(IHttpClientFactory httpFactory, ILogger<FlutterwaveGateway> logger)
{
    public string Name => "Flutterwave";

    public async Task<PaymentResult> ProcessSplitAsync(
        SplitPaymentRequest request,
        CancellationToken ct)
    {
        var http = httpFactory.CreateClient("Flutterwave");

        var payload = new
        {
            account_bank = request.WinnerBankCode,
            account_number = request.WinnerAccountNumber,
            amount = request.WinnerNetPayout,
            currency = "NGN",
            narration = $"WHT Net Payout {request.OperatorRef}",
            reference = request.InternalReference,
            meta = new[]
            {
                new { FirstName = "WHT", LastName = "Payout", Email = request.WinnerEmail }
            }
        };

        var response = await http.PostAsJsonAsync("/transfers", payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Flutterwave transfer failed for {OperatorRef}: {Body}",
                request.OperatorRef, body);
            throw new GatewayUnavailableException("Flutterwave", body);
        }

        var result = await response.Content.ReadFromJsonAsync<FlutterwaveTransferResponse>(ct);
        return new PaymentResult
        {
            GatewayReference = result?.Data?.Id.ToString() ?? request.InternalReference,
            GatewayUsed = "Flutterwave",
            Success = string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase)
        };
    }

    private sealed record FlutterwaveTransferResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("data")] FlutterwaveTransferData? Data);

    private sealed record FlutterwaveTransferData(
        [property: JsonPropertyName("id")] long Id);
}
