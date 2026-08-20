namespace GWTP.Api.Infrastructure.MultiTenancy;

public class TenantContext : ITenantContext
{
    public Guid StateId { get; set; }
    public Guid? OperatorId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
}
