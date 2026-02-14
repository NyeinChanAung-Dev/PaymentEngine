using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Infrastructure.Configuration;
using Polly;
using Polly.CircuitBreaker;

namespace PaymentOrchestration.Infrastructure.PspConnectors;

/// <summary>
/// Manages per-PSP circuit breakers using Polly's circuit breaker policy.
/// Tracks state and provides execution through the breaker for PSP calls.
/// </summary>
public class CircuitBreakerStateProvider(IOptions<AppSettings> appSettings) : ICircuitBreakerStateProvider
{
    private readonly ConcurrentDictionary<string, ResiliencePipeline<PspChargeResponse>> _chargePipelines = new();
    private readonly ConcurrentDictionary<string, ResiliencePipeline<PspRefundResponse>> _refundPipelines = new();
    private readonly CircuitBreakerOptions _options = appSettings?.Value.CircuitBreaker ?? throw new ArgumentNullException(nameof(appSettings));

    public bool IsOpen(string pspId)
    {
        // Check if any pipeline for this PSP is in open state
        if (_chargePipelines.TryGetValue(pspId, out _))
        {
            // We track state separately since Polly v8 pipelines don't expose state directly.
            // The circuit breaker will throw BrokenCircuitException when open,
            // so IsOpen is determined by attempting to check the breaker.
            // For routing purposes, we use a separate state tracker.
            return _circuitStates.TryGetValue(pspId, out var state) && state == CircuitState.Open;
        }
        return false;
    }

    private readonly ConcurrentDictionary<string, CircuitState> _circuitStates = new();

    private enum CircuitState
    {
        Closed,
        Open,
        HalfOpen
    }

    /// <summary>
    /// Executes a charge operation through the circuit breaker for the specified PSP.
    /// </summary>
    public async Task<PspChargeResponse> ExecuteCharge(
        string pspId, Func<Task<PspChargeResponse>> action)
    {
        var pipeline = _chargePipelines.GetOrAdd(pspId, _ => BuildChargePipeline(pspId));

        try
        {
            return await pipeline.ExecuteAsync(async ct => await action(), CancellationToken.None);
        }
        catch (BrokenCircuitException)
        {
            return new PspChargeResponse(
                false, null, PspResponseCode.Error_ServerError,
                $"Circuit breaker is open for PSP '{pspId}'. Requests are being short-circuited.");
        }
    }

    /// <summary>
    /// Executes a refund operation through the circuit breaker for the specified PSP.
    /// </summary>
    public async Task<PspRefundResponse> ExecuteRefund(
        string pspId, Func<Task<PspRefundResponse>> action)
    {
        var pipeline = _refundPipelines.GetOrAdd(pspId, _ => BuildRefundPipeline(pspId));

        try
        {
            return await pipeline.ExecuteAsync(async ct => await action(), CancellationToken.None);
        }
        catch (BrokenCircuitException)
        {
            return new PspRefundResponse(
                false, null, PspResponseCode.Error_ServerError,
                $"Circuit breaker is open for PSP '{pspId}'. Requests are being short-circuited.");
        }
    }

    private ResiliencePipeline<PspChargeResponse> BuildChargePipeline(string pspId)
    {
        return new ResiliencePipelineBuilder<PspChargeResponse>()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<PspChargeResponse>
            {
                FailureRatio = 1.0, // We use manual counting via consecutive failures
                SamplingDuration = TimeSpan.FromSeconds(Math.Max(_options.OpenDuration.TotalSeconds * 2, 60)),
                MinimumThroughput = _options.FailureThreshold,
                BreakDuration = _options.OpenDuration,
                ShouldHandle = new PredicateBuilder<PspChargeResponse>()
                    .HandleResult(r => IsTransientFailure(r.Code))
                    .Handle<Exception>(),
                OnOpened = args =>
                {
                    _circuitStates[pspId] = CircuitState.Open;
                    return ValueTask.CompletedTask;
                },
                OnClosed = args =>
                {
                    _circuitStates[pspId] = CircuitState.Closed;
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = args =>
                {
                    _circuitStates[pspId] = CircuitState.HalfOpen;
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    private ResiliencePipeline<PspRefundResponse> BuildRefundPipeline(string pspId)
    {
        return new ResiliencePipelineBuilder<PspRefundResponse>()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<PspRefundResponse>
            {
                FailureRatio = 1.0,
                SamplingDuration = TimeSpan.FromSeconds(Math.Max(_options.OpenDuration.TotalSeconds * 2, 60)),
                MinimumThroughput = _options.FailureThreshold,
                BreakDuration = _options.OpenDuration,
                ShouldHandle = new PredicateBuilder<PspRefundResponse>()
                    .HandleResult(r => IsTransientFailure(r.Code))
                    .Handle<Exception>(),
                OnOpened = args =>
                {
                    _circuitStates[pspId] = CircuitState.Open;
                    return ValueTask.CompletedTask;
                },
                OnClosed = args =>
                {
                    _circuitStates[pspId] = CircuitState.Closed;
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = args =>
                {
                    _circuitStates[pspId] = CircuitState.HalfOpen;
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    /// <summary>
    /// Determines if a PSP response code represents a transient failure
    /// that should count toward the circuit breaker threshold.
    /// Business declines (insufficient funds, card expired) are NOT transient.
    /// </summary>
    private static bool IsTransientFailure(PspResponseCode code) => code switch
    {
        PspResponseCode.Error_Timeout => true,
        PspResponseCode.Error_ServerError => true,
        PspResponseCode.Error_NetworkError => true,
        _ => false
    };
}