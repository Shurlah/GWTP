using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Domain.Entities;

public class State
{
    public Guid Id { get; set; }
    public string StateName { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string ContactRole { get; set; } = string.Empty;
    public StateStatus Status { get; set; } = StateStatus.Pending;
    public string? OnboardingToken { get; set; }
    public string? PasswordHash { get; set; }
    public bool MustChangePassword { get; set; } = true;
    public long CurrentReceiptSequence { get; set; }
    public int CurrentReceiptYear { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public ICollection<StateBankingConfig> BankingConfigs { get; set; } = [];
    public ICollection<StateIdentityConfig> IdentityConfigs { get; set; } = [];
    public ICollection<Operator> Operators { get; set; } = [];
}
