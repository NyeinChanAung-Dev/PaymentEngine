namespace PaymentOrchestration.Infrastructure.Configuration;

public class OutboxProcessorOptions
{
    public int PollingIntervalSeconds { get; set; } = 5;
    public TimeSpan PollingInterval => TimeSpan.FromSeconds(PollingIntervalSeconds);
}