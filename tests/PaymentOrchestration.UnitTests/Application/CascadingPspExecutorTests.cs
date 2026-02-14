using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PaymentOrchestration.Application.Orchestration;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.UnitTests.Application;

public class CascadingPspExecutorTests
{
    private readonly CascadingPspExecutor _sut = new();
    private readonly Guid _transactionId = Guid.NewGuid();

    private static PspChargeRequest CreateChargeRequest() =>
        new("cred-1", 100m, "USD", "tok_card", new Dictionary<string, string>());

    private static PspCandidate CreateCandidate(string pspId, decimal score = 1m) =>
        new(pspId, score, 0.02m, 0.95, TimeSpan.FromMilliseconds(200));

    private static RoutingResult CreateRoutingResult(params PspCandidate[] candidates) =>
        new(true, candidates.ToList().AsReadOnly(), null);

    private static IPspConnector CreateMockConnector(string pspId, PspChargeResponse response)
    {
        var connector = Substitute.For<IPspConnector>();
        connector.PspId.Returns(pspId);
        connector.Charge(Arg.Any<PspChargeRequest>()).Returns(Task.FromResult(response));
        return connector;
    }

    private static IReadOnlyDictionary<string, IPspConnector> BuildConnectorMap(
        params IPspConnector[] connectors) =>
        connectors.ToDictionary(c => c.PspId, c => c);

    [Fact]
    public async Task SuccessOnFirstPsp_ReturnsSuccessWithCorrectPspId()
    {
        var candidate = CreateCandidate("psp-a");
        var routing = CreateRoutingResult(candidate);
        var response = new PspChargeResponse(true, "txn-123", PspResponseCode.Approved, null);
        var connector = CreateMockConnector("psp-a", response);

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(), BuildConnectorMap(connector));

        result.Success.Should().BeTrue();
        result.IsDeclined.Should().BeFalse();
        result.ProcessedByPspId.Should().Be("psp-a");
        result.Response.Should().Be(response);
        result.Attempts.Should().HaveCount(1);
        result.Attempts[0].PspId.Should().Be("psp-a");
        result.Attempts[0].AttemptNumber.Should().Be(1);
    }

    [Fact]
    public async Task FallbackToSecondPsp_OnTransientError()
    {
        var candidates = new[]
        {
            CreateCandidate("psp-a", 10),
            CreateCandidate("psp-b", 5)
        };
        var routing = CreateRoutingResult(candidates);

        var errorResponse = new PspChargeResponse(false, null, PspResponseCode.Error_Timeout, "Timed out");
        var successResponse = new PspChargeResponse(true, "txn-456", PspResponseCode.Approved, null);

        var connectorA = CreateMockConnector("psp-a", errorResponse);
        var connectorB = CreateMockConnector("psp-b", successResponse);

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorA, connectorB));

        result.Success.Should().BeTrue();
        result.ProcessedByPspId.Should().Be("psp-b");
        result.Attempts.Should().HaveCount(2);
        result.Attempts[0].PspId.Should().Be("psp-a");
        result.Attempts[0].ResponseCode.Should().Be(PspResponseCode.Error_Timeout.ToString());
        result.Attempts[1].PspId.Should().Be("psp-b");
        result.Attempts[1].ResponseCode.Should().Be(PspResponseCode.Approved.ToString());
    }

    [Fact]
    public async Task StopsOnDefinitiveDecline_InsufficientFunds()
    {
        var candidates = new[]
        {
            CreateCandidate("psp-a"),
            CreateCandidate("psp-b")
        };
        var routing = CreateRoutingResult(candidates);

        var declineResponse = new PspChargeResponse(
            false, null, PspResponseCode.Declined_InsufficientFunds, "Insufficient funds");
        var connectorA = CreateMockConnector("psp-a", declineResponse);
        var connectorB = CreateMockConnector("psp-b",
            new PspChargeResponse(true, "txn-789", PspResponseCode.Approved, null));

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorA, connectorB));

        result.Success.Should().BeFalse();
        result.IsDeclined.Should().BeTrue();
        result.ProcessedByPspId.Should().BeNull();
        result.Attempts.Should().HaveCount(1);
        result.Attempts[0].PspId.Should().Be("psp-a");
        await connectorB.DidNotReceive().Charge(Arg.Any<PspChargeRequest>());
    }

    [Theory]
    [InlineData(PspResponseCode.Declined_CardExpired)]
    [InlineData(PspResponseCode.Declined_Other)]
    public async Task StopsOnDefinitiveDecline_AllDeclineTypes(PspResponseCode declineCode)
    {
        var candidates = new[] { CreateCandidate("psp-a"), CreateCandidate("psp-b") };
        var routing = CreateRoutingResult(candidates);

        var declineResponse = new PspChargeResponse(false, null, declineCode, "Declined");
        var connectorA = CreateMockConnector("psp-a", declineResponse);
        var connectorB = CreateMockConnector("psp-b",
            new PspChargeResponse(true, "txn-x", PspResponseCode.Approved, null));

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorA, connectorB));

        result.Success.Should().BeFalse();
        result.IsDeclined.Should().BeTrue();
        result.Attempts.Should().HaveCount(1);
        await connectorB.DidNotReceive().Charge(Arg.Any<PspChargeRequest>());
    }

    [Fact]
    public async Task MaxThreeAttempts_EnforcedEvenWithMoreCandidates()
    {
        var candidates = new[]
        {
            CreateCandidate("psp-a"),
            CreateCandidate("psp-b"),
            CreateCandidate("psp-c"),
            CreateCandidate("psp-d"),
            CreateCandidate("psp-e")
        };
        var routing = CreateRoutingResult(candidates);

        var errorResponse = new PspChargeResponse(false, null, PspResponseCode.Error_ServerError, "Server error");
        var connectors = candidates
            .Select(c => CreateMockConnector(c.PspId, errorResponse))
            .ToArray();

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectors));

        result.Success.Should().BeFalse();
        result.IsDeclined.Should().BeFalse();
        result.Attempts.Should().HaveCount(3);
        result.Attempts[0].PspId.Should().Be("psp-a");
        result.Attempts[1].PspId.Should().Be("psp-b");
        result.Attempts[2].PspId.Should().Be("psp-c");
    }

    [Fact]
    public async Task RecordsAllAttempts_WithCorrectAttemptNumbers()
    {
        var candidates = new[]
        {
            CreateCandidate("psp-a"),
            CreateCandidate("psp-b"),
            CreateCandidate("psp-c")
        };
        var routing = CreateRoutingResult(candidates);

        var timeoutResponse = new PspChargeResponse(false, null, PspResponseCode.Error_Timeout, "Timeout");
        var networkResponse = new PspChargeResponse(false, null, PspResponseCode.Error_NetworkError, "Network error");
        var successResponse = new PspChargeResponse(true, "txn-final", PspResponseCode.Approved, null);

        var connectorA = CreateMockConnector("psp-a", timeoutResponse);
        var connectorB = CreateMockConnector("psp-b", networkResponse);
        var connectorC = CreateMockConnector("psp-c", successResponse);

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorA, connectorB, connectorC));

        result.Success.Should().BeTrue();
        result.ProcessedByPspId.Should().Be("psp-c");
        result.Attempts.Should().HaveCount(3);
        result.Attempts[0].AttemptNumber.Should().Be(1);
        result.Attempts[1].AttemptNumber.Should().Be(2);
        result.Attempts[2].AttemptNumber.Should().Be(3);
        result.Attempts.Should().AllSatisfy(a => a.TransactionId.Should().Be(_transactionId));
    }

    [Fact]
    public async Task ExceptionFromConnector_TreatedAsTransientError()
    {
        var candidates = new[] { CreateCandidate("psp-a"), CreateCandidate("psp-b") };
        var routing = CreateRoutingResult(candidates);

        var connectorA = Substitute.For<IPspConnector>();
        connectorA.PspId.Returns("psp-a");
        connectorA.Charge(Arg.Any<PspChargeRequest>()).ThrowsAsync(new TimeoutException("Connection timed out"));

        var successResponse = new PspChargeResponse(true, "txn-ok", PspResponseCode.Approved, null);
        var connectorB = CreateMockConnector("psp-b", successResponse);

        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorA, connectorB));

        result.Success.Should().BeTrue();
        result.ProcessedByPspId.Should().Be("psp-b");
        result.Attempts.Should().HaveCount(2);
        result.Attempts[0].ResponseCode.Should().Be(PspResponseCode.Error_NetworkError.ToString());
    }

    [Fact]
    public async Task SkipsCandidateWithNoConnector()
    {
        var candidates = new[]
        {
            CreateCandidate("psp-missing"),
            CreateCandidate("psp-b")
        };
        var routing = CreateRoutingResult(candidates);

        var successResponse = new PspChargeResponse(true, "txn-ok", PspResponseCode.Approved, null);
        var connectorB = CreateMockConnector("psp-b", successResponse);

        // Only psp-b has a connector; psp-missing is skipped
        var result = await _sut.ExecuteWithCascade(
            _transactionId, routing, CreateChargeRequest(),
            BuildConnectorMap(connectorB));

        result.Success.Should().BeTrue();
        result.ProcessedByPspId.Should().Be("psp-b");
        result.Attempts.Should().HaveCount(1);
    }

    [Fact]
    public void IsTransientError_CorrectlyClassifies()
    {
        CascadingPspExecutor.IsTransientError(PspResponseCode.Error_Timeout).Should().BeTrue();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Error_ServerError).Should().BeTrue();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Error_NetworkError).Should().BeTrue();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Approved).Should().BeFalse();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Declined_InsufficientFunds).Should().BeFalse();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Declined_CardExpired).Should().BeFalse();
        CascadingPspExecutor.IsTransientError(PspResponseCode.Declined_Other).Should().BeFalse();
    }

    [Fact]
    public void IsDefinitiveDecline_CorrectlyClassifies()
    {
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Declined_InsufficientFunds).Should().BeTrue();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Declined_CardExpired).Should().BeTrue();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Declined_Other).Should().BeTrue();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Approved).Should().BeFalse();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Error_Timeout).Should().BeFalse();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Error_ServerError).Should().BeFalse();
        CascadingPspExecutor.IsDefinitiveDecline(PspResponseCode.Error_NetworkError).Should().BeFalse();
    }
}
