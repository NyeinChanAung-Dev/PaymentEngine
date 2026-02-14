namespace PaymentOrchestration.Infrastructure.Configuration;

public class FraudDetectionOptions
{
    public int VelocityThreshold { get; set; } = 10;
    public int VelocityWindowMinutes { get; set; } = 60;
    public TimeSpan VelocityWindow => TimeSpan.FromMinutes(VelocityWindowMinutes);
}