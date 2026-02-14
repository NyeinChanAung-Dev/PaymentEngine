namespace PaymentOrchestration.Infrastructure.Configuration;

public class WebhookDispatcherOptions
{
    public int MaxRetryAttempts { get; set; } = 3;
    public int InitialRetryDelaySeconds { get; set; } = 1;
    public TimeSpan InitialRetryDelay => TimeSpan.FromSeconds(InitialRetryDelaySeconds);
}