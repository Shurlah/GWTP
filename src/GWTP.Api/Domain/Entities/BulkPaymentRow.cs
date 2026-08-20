using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class BulkPaymentRow
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public Guid StateId { get; set; }
    public int RowNumber { get; set; }
    public string NIN { get; set; } = string.Empty;
    public string OperatorRef { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public decimal GrossWinnings { get; set; }
    public decimal DeductibleStake { get; set; }
    public decimal LossesIncurred { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string BankCode { get; set; } = string.Empty;
    public BulkRowStatus Status { get; set; } = BulkRowStatus.Pending;
    public string? ErrorMessage { get; set; }
    public Guid? RequestId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public BulkPaymentBatch Batch { get; set; } = null!;
}
