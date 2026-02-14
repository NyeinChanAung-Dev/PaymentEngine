using FluentAssertions;
using NSubstitute;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Application.Routing.Strategies;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.UnitTests.Application;

public class RoutingEngineTests
{
    private readonly ICircuitBreakerStateProvider _circuitBreaker;
    private readonly IPspPerformanceDataProvider _performanceProvider;
    private readonly RoutingEngine _engine;

    public RoutingEngineTests()
    {
        _circuitBreaker = Substitute.For<ICircuitBreakerStateProvider>();
        _performanceProvider = Substitute.For<IPspPerformanceDataProvider>();

        // Default: all circuit breakers closed
        _circuitBreaker.IsOpen(Arg.Any<string>()).Returns(false);

        // Default performance metrics
        _performanceProvider.GetMetrics(Arg.Any<string>()).Returns(
            new PspPerformanceMetrics(0.95, TimeSpan.FromMilliseconds(200)));

        var ruleStrategy = new MerchantRuleRoutingStrategy();
        var algorithmStrategy = new AlgorithmRoutingStrategy(_performanceProvider);
        _engine = new RoutingEngine(ruleStrategy, algorithmStrategy, _circuitBreaker);
    }

    private static RoutingContext CreateContext(
        decimal amount = 100m,
        string currency = "USD",
        string country = "US",
        string paymentMethod = "card",
        List<MerchantPspConfig>? pspConfigs = null,
        List<RoutingRule>? routingRules = null)
    {
        var configs = pspConfigs ?? new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = true, FeePercentage = 2.9m, FeeFixed = 0.30m },
            new() { PspId = "adyen", IsActive = true, FeePercentage = 2.5m, FeeFixed = 0.25m }
        };

        var rules = routingRules ?? new List<RoutingRule>();

        var merchantConfig = new MerchantConfiguration(
            Guid.NewGuid(), configs, rules);

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            Amount = amount,
            Currency = currency,
            CustomerCountry = country,
            Status = TransactionStatus.Pending
        };

        return new RoutingContext(transaction, merchantConfig, currency, amount, country, paymentMethod);
    }

    [Fact]
    public async Task Route_WithNoRules_ReturnsAlgorithmScoredCandidates()
    {
        var context = CreateContext();

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.Should().HaveCount(2);
        result.FailureReason.Should().BeNull();
    }

    [Fact]
    public async Task Route_WithMatchingRule_ReturnsRuleTargetAsTopCandidate()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = "USD", Country = "US", TargetPspId = "adyen", Priority = 1 }
        };

        var context = CreateContext(routingRules: rules);

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.First().PspId.Should().Be("adyen");
    }

    [Fact]
    public async Task Route_WithCircuitBrokenPsp_ExcludesIt()
    {
        _circuitBreaker.IsOpen("stripe").Returns(true);

        var context = CreateContext();

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.Should().NotContain(c => c.PspId == "stripe");
        result.RankedCandidates.Should().Contain(c => c.PspId == "adyen");
    }

    [Fact]
    public async Task Route_AllPspsCircuitBroken_ReturnsFailure()
    {
        _circuitBreaker.IsOpen(Arg.Any<string>()).Returns(true);

        var context = CreateContext();

        var result = await _engine.Route(context);

        result.Success.Should().BeFalse();
        result.RankedCandidates.Should().BeEmpty();
        result.FailureReason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Route_NoActivePsps_ReturnsFailure()
    {
        var configs = new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = false },
            new() { PspId = "adyen", IsActive = false }
        };

        var context = CreateContext(pspConfigs: configs);

        var result = await _engine.Route(context);

        result.Success.Should().BeFalse();
        result.RankedCandidates.Should().BeEmpty();
    }

    [Fact]
    public async Task Route_RuleFiltersByCurrency_OnlyMatchingRuleApplied()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = "EUR", TargetPspId = "stripe", Priority = 1 },
            new() { Currency = "USD", TargetPspId = "adyen", Priority = 2 }
        };

        var context = CreateContext(currency: "USD", routingRules: rules);

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.First().PspId.Should().Be("adyen");
    }

    [Fact]
    public async Task Route_RuleFiltersByAmountRange_OnlyMatchingRuleApplied()
    {
        var rules = new List<RoutingRule>
        {
            new() { MinAmount = 500m, MaxAmount = 1000m, TargetPspId = "stripe", Priority = 1 },
            new() { MinAmount = 0m, MaxAmount = 499m, TargetPspId = "adyen", Priority = 2 }
        };

        var context = CreateContext(amount: 250m, routingRules: rules);

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.First().PspId.Should().Be("adyen");
    }

    [Fact]
    public async Task Route_AlgorithmScoring_RankedByDescendingScore()
    {
        _performanceProvider.GetMetrics("stripe").Returns(
            new PspPerformanceMetrics(0.90, TimeSpan.FromMilliseconds(300)));
        _performanceProvider.GetMetrics("adyen").Returns(
            new PspPerformanceMetrics(0.98, TimeSpan.FromMilliseconds(100)));

        var context = CreateContext();

        var result = await _engine.Route(context);

        result.Success.Should().BeTrue();
        result.RankedCandidates.Should().BeInDescendingOrder(c => c.Score);
    }
}