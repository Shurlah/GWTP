using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class BulkPaymentBatch
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public Guid OperatorId { get; set; }
    public BatchStatus Status { get; set; } = BatchStatus.Validating;
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    public int ProcessedRows { get; set; }
    public int SuccessRows { get; set; }
    public int FailedRows { get; set; }
    public string? OriginalFileName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public State State { get; set; } = null!;
    public Operator Operator { get; set; } = null!;
    public ICollection<BulkPaymentRow> Rows { get; set; } = [];
}
