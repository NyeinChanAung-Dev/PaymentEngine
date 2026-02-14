using FluentAssertions;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Application.Routing.Strategies;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.UnitTests.Application;

public class MerchantRuleRoutingStrategyTests
{
    private readonly MerchantRuleRoutingStrategy _strategy = new();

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
            new() { PspId = "stripe", IsActive = true },
            new() { PspId = "adyen", IsActive = true }
        };

        var rules = routingRules ?? new List<RoutingRule>();
        var merchantConfig = new MerchantConfiguration(Guid.NewGuid(), configs, rules);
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
    public async Task Evaluate_NoRules_ReturnsEmpty()
    {
        var context = CreateContext();
        var result = await _strategy.Evaluate(context);
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_MatchingRule_ReturnsCandidateForTargetPsp()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = "USD", TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().HaveCount(1);
        result[0].PspId.Should().Be("stripe");
    }

    [Fact]
    public async Task Evaluate_RuleTargetsInactivePsp_ExcludesIt()
    {
        var configs = new List<MerchantPspConfig>
        {
            new() { PspId = "stripe", IsActive = false },
            new() { PspId = "adyen", IsActive = true }
        };

        var rules = new List<RoutingRule>
        {
            new() { Currency = "USD", TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(pspConfigs: configs, routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_MultipleMatchingRules_OrderedByPriority()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = "USD", TargetPspId = "adyen", Priority = 2 },
            new() { Currency = "USD", TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().HaveCount(2);
        result[0].PspId.Should().Be("stripe");
        result[1].PspId.Should().Be("adyen");
    }

    [Fact]
    public async Task Evaluate_CurrencyMismatch_ReturnsEmpty()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = "EUR", TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(currency: "USD", routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_CountryMismatch_ReturnsEmpty()
    {
        var rules = new List<RoutingRule>
        {
            new() { Country = "DE", TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(country: "US", routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_AmountBelowMin_ReturnsEmpty()
    {
        var rules = new List<RoutingRule>
        {
            new() { MinAmount = 500m, TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(amount: 100m, routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_AmountAboveMax_ReturnsEmpty()
    {
        var rules = new List<RoutingRule>
        {
            new() { MaxAmount = 50m, TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(amount: 100m, routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_NullFieldsInRule_TreatedAsWildcard()
    {
        var rules = new List<RoutingRule>
        {
            new() { Currency = null, Country = null, PaymentMethodType = null, TargetPspId = "stripe", Priority = 1 }
        };

        var context = CreateContext(routingRules: rules);
        var result = await _strategy.Evaluate(context);

        result.Should().HaveCount(1);
        result[0].PspId.Should().Be("stripe");
    }
}
