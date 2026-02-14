namespace PaymentOrchestration.Domain.Services;

public interface IWebhookDispatcher
{
    Task Dispatch(WebhookPayload payload, MerchantWebhookConfig config);
}

public record WebhookPayload(
    Guid EventId,
    string EventType,
    Guid TransactionId,
    string Status,
    DateTime Timestamp,
    Dictionary<string, object> Data);

public record MerchantWebhookConfig(
    string CallbackUrl,
    string WebhookSecret);
