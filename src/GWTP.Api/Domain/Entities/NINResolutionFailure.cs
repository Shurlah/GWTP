using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class NINResolutionFailure
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public string NIN { get; set; } = string.Empty;  // never log unmasked
    public Guid? RequestId { get; set; }
    public Guid? BatchId { get; set; }
    public string LastError { get; set; } = string.Empty;
    public int AttemptCount { get; set; } = 1;
    public DateTime LastAttemptAt { get; set; } = DateTime.UtcNow;
    public NINFailureStatus Status { get; set; } = NINFailureStatus.Failed;
    public string? ReviewNotes { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public State State { get; set; } = null!;
}
