using PaymentOrchestration.Application.Routing;

namespace PaymentOrchestration.Infrastructure.Services;

/// <summary>
/// A stub implementation of IPspPerformanceDataProvider that returns
/// default performance metrics. Suitable for development and testing
/// until real PSP metrics collection is implemented.
/// </summary>
public class StubPspPerformanceDataProvider : IPspPerformanceDataProvider
{
    public Task<PspPerformanceMetrics> GetMetrics(string pspId)
    {
        return Task.FromResult(new PspPerformanceMetrics(
            SuccessRate: 0.95,
            AverageLatency: TimeSpan.FromMilliseconds(200)));
    }
}
