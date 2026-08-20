using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class PaymentRequest
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public Guid OperatorId { get; set; }
    public string OperatorRef { get; set; } = string.Empty;
    public string NIN { get; set; } = string.Empty;  // never log unmasked
    public string WinnerEmail { get; set; } = string.Empty;
    public string WinnerAccountNumber { get; set; } = string.Empty;
    public string WinnerBankCode { get; set; } = string.Empty;
    public decimal GrossWinnings { get; set; }
    public decimal DeductibleStake { get; set; }
    public decimal LossesIncurred { get; set; }
    public decimal NetWinnings { get; set; }
    public decimal TaxRate { get; set; }
    public decimal WithholdingTaxAmount { get; set; }
    public decimal WinnerNetPayout { get; set; }
    public decimal GovernmentShare { get; set; }
    public decimal PlatformShare { get; set; }
    public string? GameType { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public GatewayProvider? GatewayUsed { get; set; }
    public string? GatewayReference { get; set; }
    public Guid? BulkBatchId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public State State { get; set; } = null!;
    public Operator Operator { get; set; } = null!;
    public TaxReceipt? Receipt { get; set; }
}
