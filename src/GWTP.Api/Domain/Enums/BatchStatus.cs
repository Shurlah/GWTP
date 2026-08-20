namespace GWTP.Api.Domain.Enums;

public enum BatchStatus
{
    Validating,
    AwaitingConfirmation,
    Processing,
    Completed,
    Failed
}
