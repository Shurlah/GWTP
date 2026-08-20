namespace GWTP.Api.Domain.Entities;

public class StateBankingConfig
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public string IrsName { get; set; } = string.Empty;
    public string BankAccountNumber { get; set; } = string.Empty;
    public string BankCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public decimal GovernmentSplitPercent { get; set; }
    public decimal PlatformSplitPercent { get; set; }
    public string? PaystackSubAccountCode { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;

    public State State { get; set; } = null!;
}
