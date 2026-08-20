namespace GWTP.Api.Domain.Enums;

public enum PaymentStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
    GatewayFailed,
    NoTaxDue
}
