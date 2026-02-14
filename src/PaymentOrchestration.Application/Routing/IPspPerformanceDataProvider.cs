namespace PaymentOrchestration.Application.Routing;

public interface IPspPerformanceDataProvider
{
    Task<PspPerformanceMetrics> GetMetrics(string pspId);
}

public record PspPerformanceMetrics(
    double SuccessRate,
    TimeSpan AverageLatency);
