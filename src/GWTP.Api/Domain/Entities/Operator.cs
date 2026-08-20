using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class Operator
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public string OperatorName { get; set; } = string.Empty;
    public string Tin { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? WebhookCallbackUrl { get; set; }
    public OperatorStatus Status { get; set; } = OperatorStatus.Pending;
    public bool MustChangePassword { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public State State { get; set; } = null!;
    public ICollection<PaymentRequest> PaymentRequests { get; set; } = [];
}
