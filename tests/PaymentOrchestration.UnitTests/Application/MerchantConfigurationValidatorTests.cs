using FluentAssertions;
using PaymentOrchestration.Application.Validation;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.UnitTests.Application;

public class MerchantConfigurationValidatorTests
{
    private readonly MerchantConfigurationValidator _sut = new();

    private static MerchantPspConfig ValidPspConfig() => new()
    {
        Id = Guid.NewGuid(),
        MerchantId = Guid.NewGuid(),
        PspId = "stripe",
        EncryptedCredentials = "enc_key_123",
        IsActive = true,
        FeePercentage = 2.9m,
        FeeFixed = 0.30m
    };

    private static RoutingRule ValidRoutingRule() => new()
    {
        Id = Guid.NewGuid(),
        MerchantId = Guid.NewGuid(),
        Priority = 1,
        Currency = "USD",
        Country = "US",
        TargetPspId = "stripe"
    };

    [Fact]
    public void Validate_ValidConfiguration_ReturnsSuccess()
    {
        var result = _sut.Validate([ValidPspConfig()], [ValidRoutingRule()]);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_EmptyCollections_ReturnsSuccess()
    {
        var result = _sut.Validate([], []);

        result.IsValid.Should().BeTrue();
    }

    // --- PspConfig validations ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_PspConfig_EmptyPspId_ReturnsError(string? pspId)
    {
        var config = ValidPspConfig();
        config.PspId = pspId!;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("PspId"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_PspConfig_EmptyCredentials_ReturnsError(string? creds)
    {
        var config = ValidPspConfig();
        config.EncryptedCredentials = creds!;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("EncryptedCredentials"));
    }

    [Fact]
    public void Validate_PspConfig_NegativeFeePercentage_ReturnsError()
    {
        var config = ValidPspConfig();
        config.FeePercentage = -1m;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("FeePercentage"));
    }

    [Fact]
    public void Validate_PspConfig_NegativeFeeFixed_ReturnsError()
    {
        var config = ValidPspConfig();
        config.FeeFixed = -0.5m;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("FeeFixed"));
    }

    [Fact]
    public void Validate_PspConfig_ZeroFees_ReturnsSuccess()
    {
        var config = ValidPspConfig();
        config.FeePercentage = 0m;
        config.FeeFixed = 0m;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_PspConfig_MultipleErrors_ReturnsAll()
    {
        var config = ValidPspConfig();
        config.PspId = "";
        config.EncryptedCredentials = "";
        config.FeePercentage = -1m;
        config.FeeFixed = -1m;

        var result = _sut.Validate([config], []);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().HaveCount(4);
    }

    // --- RoutingRule validations ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RoutingRule_EmptyTargetPspId_ReturnsError(string? targetPspId)
    {
        var rule = ValidRoutingRule();
        rule.TargetPspId = targetPspId!;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("TargetPspId"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_RoutingRule_InvalidPriority_ReturnsError(int priority)
    {
        var rule = ValidRoutingRule();
        rule.Priority = priority;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("Priority"));
    }

    [Fact]
    public void Validate_RoutingRule_MinAmountGreaterThanMaxAmount_ReturnsError()
    {
        var rule = ValidRoutingRule();
        rule.MinAmount = 500m;
        rule.MaxAmount = 100m;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Contains("MinAmount"));
    }

    [Fact]
    public void Validate_RoutingRule_MinAmountEqualsMaxAmount_ReturnsSuccess()
    {
        var rule = ValidRoutingRule();
        rule.MinAmount = 100m;
        rule.MaxAmount = 100m;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_RoutingRule_OnlyMinAmountSet_ReturnsSuccess()
    {
        var rule = ValidRoutingRule();
        rule.MinAmount = 100m;
        rule.MaxAmount = null;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_RoutingRule_OnlyMaxAmountSet_ReturnsSuccess()
    {
        var rule = ValidRoutingRule();
        rule.MinAmount = null;
        rule.MaxAmount = 500m;

        var result = _sut.Validate([], [rule]);

        result.IsValid.Should().BeTrue();
    }

    // --- Combined validations ---

    [Fact]
    public void Validate_MultiplePspConfigsAndRules_CollectsAllErrors()
    {
        var badConfig = ValidPspConfig();
        badConfig.PspId = "";

        var badRule = ValidRoutingRule();
        badRule.Priority = 0;

        var result = _sut.Validate(
            [ValidPspConfig(), badConfig],
            [ValidRoutingRule(), badRule]);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().HaveCount(2);
    }
}
