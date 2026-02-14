using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PaymentOrchestration.Api.Controllers;
using PaymentOrchestration.Api.DTOs;
using PaymentOrchestration.Application.Orchestration;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.UnitTests.Api;

public class PaymentsControllerTests
{
    private readonly IOrchestrationService _orchestrationService = Substitute.For<IOrchestrationService>();
    private readonly PaymentsController _controller;

    public PaymentsControllerTests()
    {
        _controller = new PaymentsController(_orchestrationService);
    }

    private static ChargeRequest ValidChargeRequest() => new(
        Amount: 100m,
        Currency: "USD",
        PaymentMethodToken: "tok_abc",
        CustomerId: Guid.NewGuid(),
        MerchantId: Guid.NewGuid(),
        IdempotencyKey: "idem-1",
        CustomerCountry: "US",
        PaymentMethodType: "card");

    #region Charge

    [Fact]
    public async Task Charge_ValidRequest_ReturnsOkWithChargeResponse()
    {
        var request = ValidChargeRequest();
        var txId = Guid.NewGuid();
        _orchestrationService.ProcessCharge(Arg.Any<ChargeCommand>())
            .Returns(new ChargeResult(txId, TransactionStatus.Pending, null, null, null));

        var result = await _controller.Charge(request);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeOfType<ChargeResponse>().Subject;
        response.TransactionId.Should().Be(txId);
        response.Status.Should().Be("Pending");
    }

    [Fact]
    public async Task Charge_MapsRequestToCommandCorrectly()
    {
        var request = ValidChargeRequest();
        ChargeCommand? captured = null;
        _orchestrationService.ProcessCharge(Arg.Do<ChargeCommand>(c => captured = c))
            .Returns(new ChargeResult(Guid.NewGuid(), TransactionStatus.Pending, null, null, null));

        await _controller.Charge(request);

        captured.Should().NotBeNull();
        captured!.MerchantId.Should().Be(request.MerchantId);
        captured.CustomerId.Should().Be(request.CustomerId);
        captured.Amount.Should().Be(request.Amount);
        captured.Currency.Should().Be(request.Currency);
        captured.IdempotencyKey.Should().Be(request.IdempotencyKey);
        captured.PaymentMethodToken.Should().Be(request.PaymentMethodToken);
        captured.CustomerCountry.Should().Be(request.CustomerCountry);
        captured.PaymentMethodType.Should().Be(request.PaymentMethodType);
    }

    [Fact]
    public async Task Charge_ArgumentException_Returns400()
    {
        _orchestrationService.ProcessCharge(Arg.Any<ChargeCommand>())
            .Throws(new ArgumentException("Invalid input"));

        var result = await _controller.Charge(ValidChargeRequest());

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Charge_InvalidOperationException_Returns400()
    {
        _orchestrationService.ProcessCharge(Arg.Any<ChargeCommand>())
            .Throws(new InvalidOperationException("Cannot process"));

        var result = await _controller.Charge(ValidChargeRequest());

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    #endregion

    #region GetStatus

    [Fact]
    public async Task GetStatus_ExistingTransaction_ReturnsOk()
    {
        var txId = Guid.NewGuid();
        _orchestrationService.GetTransactionStatus(txId)
            .Returns(TransactionStatus.Succeeded);

        var result = await _controller.GetStatus(txId);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeOfType<TransactionStatusResponse>().Subject;
        response.TransactionId.Should().Be(txId);
        response.Status.Should().Be("Succeeded");
    }

    [Fact]
    public async Task GetStatus_NotFound_Returns404()
    {
        var txId = Guid.NewGuid();
        _orchestrationService.GetTransactionStatus(txId)
            .Throws(new KeyNotFoundException());

        var result = await _controller.GetStatus(txId);

        result.Result.Should().BeOfType<NotFoundResult>();
    }

    #endregion

    #region Refund

    [Fact]
    public async Task Refund_ValidRequest_ReturnsOkWithRefundResponse()
    {
        var txId = Guid.NewGuid();
        var refundId = Guid.NewGuid();
        _orchestrationService.ProcessRefund(Arg.Any<RefundCommand>())
            .Returns(new RefundResult(refundId, TransactionStatus.Refunded, null));

        var result = await _controller.Refund(txId, new RefundRequest(50m));

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeOfType<RefundResponse>().Subject;
        response.RefundId.Should().Be(refundId);
        response.Status.Should().Be("Refunded");
    }

    [Fact]
    public async Task Refund_TransactionNotFound_Returns404()
    {
        var txId = Guid.NewGuid();
        _orchestrationService.ProcessRefund(Arg.Any<RefundCommand>())
            .Throws(new KeyNotFoundException());

        var result = await _controller.Refund(txId, new RefundRequest(50m));

        result.Result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Refund_ArgumentException_Returns400()
    {
        var txId = Guid.NewGuid();
        _orchestrationService.ProcessRefund(Arg.Any<RefundCommand>())
            .Throws(new ArgumentException("Invalid amount"));

        var result = await _controller.Refund(txId, new RefundRequest(50m));

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Refund_InvalidOperationException_Returns400()
    {
        var txId = Guid.NewGuid();
        _orchestrationService.ProcessRefund(Arg.Any<RefundCommand>())
            .Throws(new InvalidOperationException("Transaction not in refundable state"));

        var result = await _controller.Refund(txId, new RefundRequest(50m));

        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Refund_MapsCommandCorrectly()
    {
        var txId = Guid.NewGuid();
        RefundCommand? captured = null;
        _orchestrationService.ProcessRefund(Arg.Do<RefundCommand>(c => captured = c))
            .Returns(new RefundResult(Guid.NewGuid(), TransactionStatus.Refunded, null));

        await _controller.Refund(txId, new RefundRequest(75.50m));

        captured.Should().NotBeNull();
        captured!.TransactionId.Should().Be(txId);
        captured.Amount.Should().Be(75.50m);
    }

    #endregion
}
