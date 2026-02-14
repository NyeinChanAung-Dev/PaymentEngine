namespace PaymentOrchestration.Infrastructure.Configuration;

public class JwtOptions
{
    public string Key { get; set; } = "default-dev-key-at-least-32-chars!!";
    public string Issuer { get; set; } = "PaymentOrchestration";
    public string Audience { get; set; } = "PaymentOrchestration";
}

public class AppSettings
{
    public JwtOptions Jwt { get; set; } = new();
    public EncryptionKeyOptions Encryption { get; set; } = new();
    public FraudDetectionOptions FraudDetection { get; set; } = new();
    public OutboxProcessorOptions OutboxProcessor { get; set; } = new();
    public WebhookDispatcherOptions WebhookDispatcher { get; set; } = new();
    public CircuitBreakerOptions CircuitBreaker { get; set; } = new();
}