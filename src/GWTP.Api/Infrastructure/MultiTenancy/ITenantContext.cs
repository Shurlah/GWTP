namespace GWTP.Api.Infrastructure.MultiTenancy;

public interface ITenantContext
{
    Guid StateId { get; }
    Guid? OperatorId { get; }
    string Role { get; }
    string UserId { get; }
}
