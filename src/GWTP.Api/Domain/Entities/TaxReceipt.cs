namespace GWTP.Api.Domain.Entities;

public class TaxReceipt
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public Guid RequestId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;  // WHT/{STATE}/{YEAR}/{SEQ}
    public string? WinnerName { get; set; }
    public string NINMasked { get; set; } = string.Empty;
    public string WinnerEmail { get; set; } = string.Empty;
    public decimal GrossWinnings { get; set; }
    public decimal WithholdingTax { get; set; }
    public decimal NetPayout { get; set; }
    public string TaxAuthorityName { get; set; } = string.Empty;
    public string OperatorName { get; set; } = string.Empty;
    public string? ReceiptFileUrl { get; set; }
    public bool EmailSent { get; set; }
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public State State { get; set; } = null!;
    public PaymentRequest Request { get; set; } = null!;
}
