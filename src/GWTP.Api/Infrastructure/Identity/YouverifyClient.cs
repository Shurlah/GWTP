using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace GWTP.Api.Infrastructure.Identity;

public record NINVerificationResult(
    string NIN,
    string FullName,
    string? DateOfBirth,
    string? StateOfResidence,
    string? PhoneNumber,
    bool IsResident);

public class YouverifyClient(IHttpClientFactory httpFactory, ILogger<YouverifyClient> logger)
{
    public async Task<NINVerificationResult> VerifyNINAsync(
        string nin,
        string apiToken,
        CancellationToken ct)
    {
        var masked = Mask(nin);
        var http = httpFactory.CreateClient("Youverify");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/v2/verifications/identities/nin");
        req.Headers.Add("token", apiToken);
        req.Content = JsonContent.Create(new { id = nin, isSubjectConsent = true });

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(req, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Youverify HTTP error for NIN {MaskedNin}: {Error}", masked, ex.Message);
            throw new NINVerificationException(masked, "HTTP request failed: " + ex.Message);
        }

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Youverify {Status} for NIN {MaskedNin}", response.StatusCode, masked);
            throw new NINVerificationException(masked, $"Youverify returned {(int)response.StatusCode}");
        }

        var result = await response.Content.ReadFromJsonAsync<YouverifyResponse>(ct);
        if (result?.Data is null)
            throw new NINVerificationException(masked, "Youverify returned no data");

        var d = result.Data;
        var fullName = string.Join(" ",
            new[] { d.FirstName, d.MiddleName, d.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var isResident = !string.Equals(d.ResidenceState, "diaspora", StringComparison.OrdinalIgnoreCase);

        logger.LogInformation("NIN verified for {MaskedNin}", masked);

        return new NINVerificationResult(
            NIN: nin,
            FullName: fullName,
            DateOfBirth: d.DateOfBirth,
            StateOfResidence: d.ResidenceState,
            PhoneNumber: d.Mobile,
            IsResident: isResident);
    }

    internal static string Mask(string nin) =>
        nin.Length >= 5 ? nin[..3] + "****" + nin[^2..] : "***";

    private sealed record YouverifyResponse(
        [property: JsonPropertyName("status")] bool Status,
        [property: JsonPropertyName("data")] YouverifyData? Data);

    private sealed record YouverifyData(
        [property: JsonPropertyName("first_name")] string? FirstName,
        [property: JsonPropertyName("middle_name")] string? MiddleName,
        [property: JsonPropertyName("last_name")] string? LastName,
        [property: JsonPropertyName("date_of_birth")] string? DateOfBirth,
        [property: JsonPropertyName("residence_state")] string? ResidenceState,
        [property: JsonPropertyName("mobile")] string? Mobile);
}

public sealed class NINVerificationException(string maskedNin, string detail)
    : Exception($"NIN verification failed for {maskedNin}: {detail}")
{
    public string MaskedNin { get; } = maskedNin;
}
