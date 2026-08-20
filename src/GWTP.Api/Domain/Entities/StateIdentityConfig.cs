namespace GWTP.Api.Domain.Entities;

public class StateIdentityConfig
{
    public Guid Id { get; set; }
    public Guid StateId { get; set; }
    public string Provider { get; set; } = "Youverify";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;  // AES-256 encrypted
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public State State { get; set; } = null!;
}
