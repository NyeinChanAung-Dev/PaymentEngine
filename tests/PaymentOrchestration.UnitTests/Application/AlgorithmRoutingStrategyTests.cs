using FluentAssertions;
using NSubstitute;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Application.Routing.Strategies;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.UnitTests.Application;

public class AlgorithmRoutingStrategyTests
{
    private readonly IPspPerformanceDataProvider _performanceProvider;
    private readonly AlgorithmRoutingStrategy _strategy;

    public AlgorithmRoutingStrategyTests()
    {
        _performanceProvider = Substitute.For<IPspPerformanceDataProvider>();
        _strategy = new AlgorithmRoutingStrategy(_performanceProvider);
    }

    private static RoutingContext CreateContext(
        decimal amount = 100m,
        List<MerchantPspConfig>? pspConfigs = null)
    {
        var configs = pspConfigs ?? new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = true, FeePercentage = 2.9m, FeeFixed = 0.30m },
            new() { PspId = "adyen", IsActive = true, FeePercentage = 2.5m, FeeFixed = 0.25m }
        };

        var merchantConfig = new MerchantConfiguration(Guid.NewGuid(), configs, new List<RoutingRule>());
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            Amount = amount,
            Currency = "USD",
            Status = TransactionStatus.Pending
        };

        return new RoutingContext(transaction, merchantConfig, "USD", amount, "US", "card");
    }

    [Fact]
    public async Task Evaluate_NoActivePsps_ReturnsEmpty()
    {
        var configs = new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = false }
        };

        var context = CreateContext(pspConfigs: configs);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_ReturnsCandidatesSortedByDescendingScore()
    {
        _performanceProvider.GetMetrics("stripe").Returns(
            new PspPerformanceMetrics(0.85, TimeSpan.FromMilliseconds(400)));
        _performanceProvider.GetMetrics("adyen").Returns(
            new PspPerformanceMetrics(0.98, TimeSpan.FromMilliseconds(100)));

        var context = CreateContext();
        var result = await _strategy.Evaluate(context);

        result.Should().HaveCount(2);
        result.Should().BeInDescendingOrder(c => c.Score);
        result[0].PspId.Should().Be("adyen");
    }

    [Fact]
    public async Task Evaluate_CalculatesEstimatedFee()
    {
        _performanceProvider.GetMetrics(Arg.Any<string>()).Returns(
            new PspPerformanceMetrics(0.95, TimeSpan.FromMilliseconds(200)));

        var configs = new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = true, FeePercentage = 2.9m, FeeFixed = 0.30m }
        };

        var context = CreateContext(amount: 100m, pspConfigs: configs);
        var result = await _strategy.Evaluate(context);

        // Fee = 2.9% of 100 + 0.30 = 2.90 + 0.30 = 3.20
        result.Should().HaveCount(1);
        result[0].EstimatedFee.Should().Be(3.20m);
    }

    [Fact]
    public async Task Evaluate_ScoresAreNormalized_BetweenZeroAndOne()
    {
        _performanceProvider.GetMetrics(Arg.Any<string>()).Returns(
            new PspPerformanceMetrics(0.95, TimeSpan.FromMilliseconds(200)));

        var context = CreateContext();
        var result = await _strategy.Evaluate(context);

        foreach (var candidate in result)
        {
            candidate.Score.Should().BeGreaterThanOrEqualTo(0m);
            candidate.Score.Should().BeLessThanOrEqualTo(1m);
        }
    }
}
