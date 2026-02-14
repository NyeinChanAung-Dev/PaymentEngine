using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Infrastructure.PspConnectors;
using FluentAssertions;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class PspConnectorTests
{
    private readonly StubPspConnector _connector = new();

    [Fact]
    public void StubPspConnector_HasDefaultPspId()
    {
        _connector.PspId.Should().Be("stub-psp");
    }

    [Fact]
    public void StubPspConnector_CanBeCreatedWithCustomPspId()
    {
        var connector = new StubPspConnector("custom-psp");
        connector.PspId.Should().Be("custom-psp");
    }

    [Fact]
    public async Task Charge_ReturnsApprovedByDefault()
    {
        var request = CreateChargeRequest();

        var response = await _connector.Charge(request);

        response.Success.Should().BeTrue();
        response.Code.Should().Be(PspResponseCode.Approved);
        response.PspTransactionId.Should().NotBeNullOrEmpty();
        response.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Charge_CapturesLastRequest()
    {
        var request = CreateChargeRequest(amount: 99.99m, currency: "EUR");

        await _connector.Charge(request);

        _connector.LastChargeRequest.Should().NotBeNull();
        _connector.LastChargeRequest!.Amount.Should().Be(99.99m);
        _connector.LastChargeRequest.Currency.Should().Be("EUR");
    }

    [Fact]
    public async Task Charge_ReturnsConfiguredFailureResponse()
    {
        var failureResponse = new PspChargeResponse(
            false, null, PspResponseCode.Declined_InsufficientFunds, "Not enough funds");
        _connector.SetNextChargeResponse(failureResponse);

        var response = await _connector.Charge(CreateChargeRequest());

        response.Success.Should().BeFalse();
        response.Code.Should().Be(PspResponseCode.Declined_InsufficientFunds);
        response.ErrorMessage.Should().Be("Not enough funds");
        response.PspTransactionId.Should().BeNull();
    }

    [Fact]
    public async Task Refund_ReturnsApprovedByDefault()
    {
        var request = CreateRefundRequest();

        var response = await _connector.Refund(request);

        response.Success.Should().BeTrue();
        response.Code.Should().Be(PspResponseCode.Approved);
        response.PspRefundId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Refund_CapturesLastRequest()
    {
        var request = CreateRefundRequest(amount: 50.00m);

        await _connector.Refund(request);

        _connector.LastRefundRequest.Should().NotBeNull();
        _connector.LastRefundRequest!.Amount.Should().Be(50.00m);
    }

    [Fact]
    public async Task Refund_ReturnsConfiguredFailureResponse()
    {
        var failureResponse = new PspRefundResponse(
            false, null, PspResponseCode.Error_ServerError, "PSP unavailable");
        _connector.SetNextRefundResponse(failureResponse);

        var response = await _connector.Refund(CreateRefundRequest());

        response.Success.Should().BeFalse();
        response.Code.Should().Be(PspResponseCode.Error_ServerError);
        response.ErrorMessage.Should().Be("PSP unavailable");
    }

    [Fact]
    public async Task GetStatus_ReturnsConfiguredResponse()
    {
        var txnId = "txn-123";

        var response = await _connector.GetStatus(txnId);

        response.Found.Should().BeTrue();
        response.Status.Should().Be("succeeded");
        _connector.LastStatusTransactionId.Should().Be(txnId);
    }

    [Fact]
    public async Task GetStatus_ReturnsConfiguredNotFoundResponse()
    {
        _connector.SetNextStatusResponse(new PspStatusResponse(false, null, null, "Not found"));

        var response = await _connector.GetStatus("unknown-txn");

        response.Found.Should().BeFalse();
        response.ErrorMessage.Should().Be("Not found");
    }

    [Fact]
    public void MapPspResponseCodeToPoeErrorCode_MapsAllCodes()
    {
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Approved)
            .Should().Be(PoeErrorCode.None);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Declined_InsufficientFunds)
            .Should().Be(PoeErrorCode.InsufficientFunds);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Declined_CardExpired)
            .Should().Be(PoeErrorCode.CardExpired);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Declined_Other)
            .Should().Be(PoeErrorCode.CardDeclined);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Error_Timeout)
            .Should().Be(PoeErrorCode.Timeout);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Error_ServerError)
            .Should().Be(PoeErrorCode.ServerError);
        BasePspConnector.MapPspResponseCodeToPoeErrorCode(PspResponseCode.Error_NetworkError)
            .Should().Be(PoeErrorCode.NetworkError);
    }

    [Fact]
    public void StubPspConnector_ImplementsIPspConnector()
    {
        _connector.Should().BeAssignableTo<IPspConnector>();
    }

    private static PspChargeRequest CreateChargeRequest(
        decimal amount = 100.00m, string currency = "USD") =>
        new("cred-123", amount, currency, "tok_card_123", new Dictionary<string, string>());

    private static PspRefundRequest CreateRefundRequest(decimal amount = 100.00m) =>
        new("cred-123", "psp-txn-456", amount, "USD", new Dictionary<string, string>());
}