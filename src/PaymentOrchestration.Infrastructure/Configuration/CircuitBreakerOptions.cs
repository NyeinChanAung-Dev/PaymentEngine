namespace PaymentOrchestration.Infrastructure.Configuration;

/// <summary>
/// Configuration options for the PSP circuit breaker.
/// </summary>
public class CircuitBreakerOptions
{
    /// <summary>
    /// Number of consecutive failures before the circuit breaker opens.
    /// Default: 5.
    /// </summary>
    public int FailureThreshold { get; set; } = 5;

    /// <summary>
    /// Duration in seconds the circuit breaker stays open before transitioning to half-open.
    /// Default: 30.
    /// </summary>
    public int OpenDurationSeconds { get; set; } = 30;

    /// <summary>
    /// Computed duration the circuit breaker stays open.
    /// </summary>
    public TimeSpan OpenDuration => TimeSpan.FromSeconds(OpenDurationSeconds);
}