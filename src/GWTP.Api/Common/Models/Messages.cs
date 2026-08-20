namespace GWTP.Api.Common.Models;

public record BulkChunkReadyMessage(Guid BatchId, List<Guid> RowIds, Guid StateId);
public record ReceiptGenerationMessage(Guid RequestId, Guid StateId);
public record OperatorNotificationMessage(Guid RequestId, string WebhookUrl, object Payload);
