using SendGrid;
using SendGrid.Helpers.Mail;

namespace GWTP.Api.Infrastructure.Notifications;

public class EmailService(IConfiguration config, ILogger<EmailService> logger)
{
    public async Task SendReceiptEmailAsync(
        string toEmail,
        string toName,
        string receiptNumber,
        string receiptUrl,
        CancellationToken ct)
    {
        var apiKey = config["SendGrid:ApiKey"];
        var fromEmail = config["SendGrid:FromEmail"] ?? "receipts@gwtp.ng";
        var fromName = config["SendGrid:FromName"] ?? "GWTP Tax Receipts";

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.LogWarning("SendGrid API key not configured — receipt email skipped for {ReceiptNumber}", receiptNumber);
            return;
        }

        var client = new SendGridClient(apiKey);
        var msg = new SendGridMessage
        {
            From = new EmailAddress(fromEmail, fromName),
            Subject = $"Your Withholding Tax Receipt — {receiptNumber}",
            HtmlContent = BuildHtml(toName, receiptNumber, receiptUrl),
            PlainTextContent = $"Your WHT receipt ({receiptNumber}) is available at: {receiptUrl}"
        };
        msg.AddTo(new EmailAddress(toEmail, toName));

        var response = await client.SendEmailAsync(msg, ct);

        if ((int)response.StatusCode >= 400)
        {
            var body = await response.Body.ReadAsStringAsync(ct);
            logger.LogWarning("SendGrid failed for {ReceiptNumber}: {Status} {Body}",
                receiptNumber, response.StatusCode, body);
        }
        else
        {
            logger.LogInformation("Receipt email sent for {ReceiptNumber} to {Email}",
                receiptNumber, toEmail);
        }
    }

    private static string BuildHtml(string name, string receiptNumber, string receiptUrl) => $"""
        <div style="font-family:sans-serif;max-width:600px;margin:0 auto">
          <h2 style="color:#1a1a2e">Gaming Withholding Tax Receipt</h2>
          <p>Dear {name},</p>
          <p>Your withholding tax receipt has been generated as required under the JTB Withholding Regulations 2024.</p>
          <table style="width:100%;border-collapse:collapse">
            <tr>
              <td style="padding:8px;font-weight:bold">Receipt Number</td>
              <td style="padding:8px">{receiptNumber}</td>
            </tr>
          </table>
          <p style="margin-top:24px">
            <a href="{receiptUrl}"
               style="background:#1a1a2e;color:white;padding:12px 24px;text-decoration:none;border-radius:4px">
              View / Download Receipt
            </a>
          </p>
          <p style="color:#888;font-size:12px;margin-top:32px">
            This is an automated receipt. Do not reply to this email.
          </p>
        </div>
        """;
}
