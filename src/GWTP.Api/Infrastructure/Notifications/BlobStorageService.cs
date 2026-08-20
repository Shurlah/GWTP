using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace GWTP.Api.Infrastructure.Notifications;

public class BlobStorageService(IHttpClientFactory httpFactory, IConfiguration config)
{
    public async Task<string> UploadPdfAsync(
        byte[] pdfBytes,
        string publicId,
        CancellationToken ct)
    {
        var cloudName = config["Cloudinary:CloudName"]!;
        var apiKey = config["Cloudinary:ApiKey"]!;
        var apiSecret = config["Cloudinary:ApiSecret"]!;

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var folder = "receipts";

        // Signature: SHA1(folder=...&public_id=...&timestamp=...{apiSecret})
        var paramStr = $"folder={folder}&public_id={publicId}&timestamp={timestamp}";
        var sigInput = paramStr + apiSecret;
        var signature = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(sigInput)))
            .ToLowerInvariant();

        var url = $"https://api.cloudinary.com/v1_1/{cloudName}/raw/upload";
        var http = httpFactory.CreateClient();

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(pdfBytes)
            { Headers = { ContentType = MediaTypeHeaderValue.Parse("application/pdf") } },
            "file", $"{publicId}.pdf");
        form.Add(new StringContent(folder), "folder");
        form.Add(new StringContent(publicId), "public_id");
        form.Add(new StringContent(timestamp), "timestamp");
        form.Add(new StringContent(apiKey), "api_key");
        form.Add(new StringContent(signature), "signature");

        var response = await http.PostAsync(url, form, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<CloudinaryUploadResponse>(ct);

        return result?.SecureUrl
            ?? throw new InvalidOperationException("Cloudinary returned no secure_url");
    }

    private sealed record CloudinaryUploadResponse(
        [property: JsonPropertyName("secure_url")] string? SecureUrl,
        [property: JsonPropertyName("public_id")] string? PublicId);
}
