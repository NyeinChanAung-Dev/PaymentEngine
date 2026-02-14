using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.UnitTests.Application;

public class FraudDetectionServiceTests
{
    private readonly ITransactionRepository _transactionRepo;
    private readonly FraudDetectionOptions _options;
    private readonly FraudDetectionService _sut;

    private static readonly Guid CustomerId = Guid.NewGuid();

    public FraudDetectionServiceTests()
    {
        _transactionRepo = Substitute.For<ITransactionRepository>();
        _options = new FraudDetectionOptions
        {
            VelocityThreshold = 10,
            VelocityWindowMinutes = 60
        };
        _sut = new FraudDetectionService(_transactionRepo, Options.Create(new AppSettings { FraudDetection = _options }));
    }

    private static FraudCheckContext CreateContext(string country = "US") => new(
        CustomerId: CustomerId,
        Amount: 100m,
        Currency: "USD",
        CustomerCountry: country,
        IpAddress: "192.168.1.1",
        PaymentMethodToken: "tok_test");

    private static List<Transaction> CreateRecentTransactions(int count, string country = "US")
    {
        return Enumerable.Range(0, count).Select(i => new Transaction
        {
            Id = Guid.NewGuid(),
            CustomerId = CustomerId,
            Amount = 50m,
            Currency = "USD",
            CustomerCountry = country,
            Status = TransactionStatus.Succeeded,
            CreatedAt = DateTime.UtcNow.AddMinutes(-i)
        }).ToList();
    }

    [Fact]
    public async Task Evaluate_NoRecentTransactions_ReturnsAllow()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(new List<Transaction>());

        var result = await _sut.Evaluate(CreateContext());

        result.IsSuspicious.Should().BeFalse();
        result.RecommendedAction.Should().Be(FraudAction.Allow);
        result.TriggeredRules.Should().BeEmpty();
    }

    [Fact]
    public async Task Evaluate_BelowVelocityThreshold_ReturnsAllow()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(5));

        var result = await _sut.Evaluate(CreateContext());

        result.IsSuspicious.Should().BeFalse();
        result.RecommendedAction.Should().Be(FraudAction.Allow);
    }

    [Fact]
    public async Task Evaluate_AtVelocityThreshold_ReturnsBlock()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(10));

        var result = await _sut.Evaluate(CreateContext());

        result.IsSuspicious.Should().BeTrue();
        result.RecommendedAction.Should().Be(FraudAction.Block);
        result.TriggeredRules.Should().ContainSingle(r => r.StartsWith("Velocity:"));
    }

    [Fact]
    public async Task Evaluate_AboveVelocityThreshold_ReturnsBlock()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(15));

        var result = await _sut.Evaluate(CreateContext());

        result.IsSuspicious.Should().BeTrue();
        result.RecommendedAction.Should().Be(FraudAction.Block);
    }

    [Fact]
    public async Task Evaluate_GeoAnomaly_ReturnsReview()
    {
        // Most recent transaction was from US, but current request is from GB
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(1, "US"));

        var result = await _sut.Evaluate(CreateContext(country: "GB"));

        result.IsSuspicious.Should().BeTrue();
        result.RecommendedAction.Should().Be(FraudAction.Review);
        result.TriggeredRules.Should().ContainSingle(r => r.StartsWith("GeoAnomaly:"));
    }

    [Fact]
    public async Task Evaluate_SameCountry_NoGeoAnomaly()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(1, "US"));

        var result = await _sut.Evaluate(CreateContext(country: "US"));

        result.IsSuspicious.Should().BeFalse();
        result.RecommendedAction.Should().Be(FraudAction.Allow);
    }

    [Fact]
    public async Task Evaluate_VelocityAndGeoAnomaly_ReturnsBlock()
    {
        // Both velocity exceeded AND country mismatch
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(12, "US"));

        var result = await _sut.Evaluate(CreateContext(country: "GB"));

        result.IsSuspicious.Should().BeTrue();
        result.RecommendedAction.Should().Be(FraudAction.Block);
        result.TriggeredRules.Should().HaveCount(2);
    }

    [Fact]
    public async Task Evaluate_CustomThreshold_Respected()
    {
        var customOptions = new FraudDetectionOptions
        {
            VelocityThreshold = 3,
            VelocityWindowMinutes = 30
        };
        var sut = new FraudDetectionService(_transactionRepo, Options.Create(new AppSettings { FraudDetection = customOptions }));

        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(3));

        var result = await sut.Evaluate(CreateContext());

        result.IsSuspicious.Should().BeTrue();
        result.RecommendedAction.Should().Be(FraudAction.Block);
    }

    [Fact]
    public async Task Evaluate_GeoAnomaly_CaseInsensitive()
    {
        _transactionRepo.GetRecentByCustomerId(CustomerId, Arg.Any<DateTime>())
            .Returns(CreateRecentTransactions(1, "us"));

        var result = await _sut.Evaluate(CreateContext(country: "US"));

        result.IsSuspicious.Should().BeFalse();
        result.RecommendedAction.Should().Be(FraudAction.Allow);
    }
}