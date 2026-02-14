using Microsoft.Extensions.Options;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.PspConnectors;
using FluentAssertions;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class CircuitBreakerTests
{
    private static CircuitBreakerOptions DefaultOptions(int threshold = 5, int openSeconds = 2) =>
        new() { FailureThreshold = threshold, OpenDurationSeconds = openSeconds };

    private static CircuitBreakerStateProvider CreateProvider(CircuitBreakerOptions? opts = null) =>
        new(Options.Create(new AppSettings { CircuitBreaker = opts ?? DefaultOptions() }));

    private static PspChargeRequest CreateChargeRequest() =>
        new("cred-123", 100m, "USD", "tok_card_123", new Dictionary<string, string>());

    private static PspRefundRequest CreateRefundRequest() =>
        new("cred-123", "psp-txn-456", 100m, "USD", new Dictionary<string, string>());

    [Fact]
    public void IsOpen_ReturnsFalse_WhenNoPipelineExists()
    {
        var provider = CreateProvider();

        provider.IsOpen("unknown-psp").Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteCharge_PassesThroughWhenClosed()
    {
        var provider = CreateProvider();
        var expected = new PspChargeResponse(true, "txn-1", PspResponseCode.Approved, null);

        var result = await provider.ExecuteCharge("psp-a", () => Task.FromResult(expected));

        result.Should().Be(expected);
    }

    [Fact]
    public async Task ExecuteRefund_PassesThroughWhenClosed()
    {
        var provider = CreateProvider();
        var expected = new PspRefundResponse(true, "ref-1", PspResponseCode.Approved, null);

        var result = await provider.ExecuteRefund("psp-a", () => Task.FromResult(expected));

        result.Should().Be(expected);
    }

    [Fact]
    public async Task CircuitBreaker_OpensAfterConsecutiveTransientFailures()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));
        var failure = new PspChargeResponse(false, null, PspResponseCode.Error_ServerError, "Server error");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));
        }

        provider.IsOpen("psp-a").Should().BeTrue();
    }

    [Fact]
    public async Task CircuitBreaker_ShortCircuitsWhenOpen()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));
        var failure = new PspChargeResponse(false, null, PspResponseCode.Error_ServerError, "Server error");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));
        }

        bool actionInvoked = false;
        var result = await provider.ExecuteCharge("psp-a", () =>
        {
            actionInvoked = true;
            return Task.FromResult(new PspChargeResponse(true, "txn-1", PspResponseCode.Approved, null));
        });

        actionInvoked.Should().BeFalse();
        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Circuit breaker is open");
    }

    [Fact]
    public async Task CircuitBreaker_DoesNotOpenOnBusinessDeclines()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));

        var decline = new PspChargeResponse(false, null, PspResponseCode.Declined_InsufficientFunds, "No funds");
        for (int i = 0; i < 5; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(decline));
        }

        provider.IsOpen("psp-a").Should().BeFalse();
    }

    [Fact]
    public async Task CircuitBreaker_TransitionsToHalfOpenAfterDuration()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 1));
        var failure = new PspChargeResponse(false, null, PspResponseCode.Error_Timeout, "Timeout");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));
        }

        provider.IsOpen("psp-a").Should().BeTrue();

        await Task.Delay(TimeSpan.FromSeconds(1.5));

        var success = new PspChargeResponse(true, "txn-1", PspResponseCode.Approved, null);
        var result = await provider.ExecuteCharge("psp-a", () => Task.FromResult(success));

        result.Success.Should().BeTrue();
        provider.IsOpen("psp-a").Should().BeFalse();
    }

    [Fact]
    public async Task CircuitBreaker_ReopensOnFailedProbe()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 1));
        var failure = new PspChargeResponse(false, null, PspResponseCode.Error_NetworkError, "Network error");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));
        }

        provider.IsOpen("psp-a").Should().BeTrue();

        await Task.Delay(TimeSpan.FromSeconds(1.5));

        var result = await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));

        result.Success.Should().BeFalse();
        provider.IsOpen("psp-a").Should().BeTrue();
    }

    [Fact]
    public async Task CircuitBreaker_TracksPerPspIndependently()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));
        var failure = new PspChargeResponse(false, null, PspResponseCode.Error_ServerError, "Error");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteCharge("psp-a", () => Task.FromResult(failure));
        }

        provider.IsOpen("psp-a").Should().BeTrue();
        provider.IsOpen("psp-b").Should().BeFalse();

        var success = new PspChargeResponse(true, "txn-1", PspResponseCode.Approved, null);
        var result = await provider.ExecuteCharge("psp-b", () => Task.FromResult(success));
        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task CircuitBreaker_RefundAlsoTripsBreaker()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));
        var failure = new PspRefundResponse(false, null, PspResponseCode.Error_ServerError, "Error");

        for (int i = 0; i < 3; i++)
        {
            await provider.ExecuteRefund("psp-a", () => Task.FromResult(failure));
        }

        var result = await provider.ExecuteRefund("psp-a", () =>
            Task.FromResult(new PspRefundResponse(true, "ref-1", PspResponseCode.Approved, null)));

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Circuit breaker is open");
    }

    [Fact]
    public async Task BasePspConnector_IntegratesWithCircuitBreaker()
    {
        var provider = CreateProvider(DefaultOptions(threshold: 3, openSeconds: 30));

        var connector = new StubPspConnector("test-psp");
        connector.SetCircuitBreaker(provider);

        connector.SetNextChargeResponse(
            new PspChargeResponse(false, null, PspResponseCode.Error_ServerError, "Error"));

        for (int i = 0; i < 3; i++)
        {
            await connector.Charge(CreateChargeRequest());
        }

        connector.SetNextChargeResponse(
            new PspChargeResponse(true, "txn-1", PspResponseCode.Approved, null));

        var result = await connector.Charge(CreateChargeRequest());
        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Circuit breaker is open");
    }

    [Fact]
    public async Task BasePspConnector_WorksWithoutCircuitBreaker()
    {
        var connector = new StubPspConnector("test-psp");

        var result = await connector.Charge(CreateChargeRequest());
        result.Success.Should().BeTrue();
    }

    [Fact]
    public void CircuitBreakerOptions_HasCorrectDefaults()
    {
        var options = new CircuitBreakerOptions();

        options.FailureThreshold.Should().Be(5);
        options.OpenDuration.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Constructor_ThrowsOnNullOptions()
    {
        var act = () => new CircuitBreakerStateProvider((IOptions<AppSettings>)null!);
        act.Should().Throw<ArgumentNullException>();
    }
}