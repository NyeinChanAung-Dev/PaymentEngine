using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PaymentOrchestration.Api.Controllers;
using PaymentOrchestration.Api.DTOs;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;

namespace PaymentOrchestration.UnitTests.Api;

public class CustomersControllerTests
{
    private readonly IPaymentMethodRepository _paymentMethodRepo = Substitute.For<IPaymentMethodRepository>();
    private readonly ITokenizationService _tokenizationService = Substitute.For<ITokenizationService>();
    private readonly CustomersController _controller;

    public CustomersControllerTests()
    {
        _controller = new CustomersController(_paymentMethodRepo, _tokenizationService);
    }

    #region AddPaymentMethod

    [Fact]
    public async Task AddPaymentMethod_ValidRequest_ReturnsCreatedWithResponse()
    {
        var customerId = Guid.NewGuid();
        var request = new AddPaymentMethodRequest("4111111111111111", "Visa", "12", "2030");
        _tokenizationService.Tokenize("4111111111111111").Returns("tok_xyz");
        _paymentMethodRepo.Create(Arg.Any<PaymentMethod>())
            .Returns(ci => ci.Arg<PaymentMethod>());

        var result = await _controller.AddPaymentMethod(customerId, request);

        var created = result.Result.Should().BeOfType<CreatedResult>().Subject;
        var response = created.Value.Should().BeOfType<PaymentMethodResponse>().Subject;
        response.Token.Should().Be("tok_xyz");
        response.LastFourDigits.Should().Be("1111");
        response.CardBrand.Should().Be("Visa");
        response.ExpiryMonth.Should().Be("12");
        response.ExpiryYear.Should().Be("2030");
    }

    [Fact]
    public async Task AddPaymentMethod_TokenizesCardNumber()
    {
        var customerId = Guid.NewGuid();
        var request = new AddPaymentMethodRequest("4111111111111111", "Visa", "12", "2030");
        _tokenizationService.Tokenize("4111111111111111").Returns("tok_secure");
        _paymentMethodRepo.Create(Arg.Any<PaymentMethod>())
            .Returns(ci => ci.Arg<PaymentMethod>());

        await _controller.AddPaymentMethod(customerId, request);

        _tokenizationService.Received(1).Tokenize("4111111111111111");
    }

    [Fact]
    public async Task AddPaymentMethod_PersistsWithCorrectCustomerId()
    {
        var customerId = Guid.NewGuid();
        var request = new AddPaymentMethodRequest("4111111111111111", "Visa", "12", "2030");
        _tokenizationService.Tokenize(Arg.Any<string>()).Returns("tok_test");
        PaymentMethod? captured = null;
        _paymentMethodRepo.Create(Arg.Do<PaymentMethod>(pm => captured = pm))
            .Returns(ci => ci.Arg<PaymentMethod>());

        await _controller.AddPaymentMethod(customerId, request);

        captured.Should().NotBeNull();
        captured!.CustomerId.Should().Be(customerId);
        captured.Token.Should().Be("tok_test");
        captured.LastFourDigits.Should().Be("1111");
    }

    [Fact]
    public async Task AddPaymentMethod_ExtractsLastFourDigits()
    {
        var customerId = Guid.NewGuid();
        var request = new AddPaymentMethodRequest("5500000000005678", "Mastercard", "06", "2028");
        _tokenizationService.Tokenize(Arg.Any<string>()).Returns("tok_mc");
        _paymentMethodRepo.Create(Arg.Any<PaymentMethod>())
            .Returns(ci => ci.Arg<PaymentMethod>());

        var result = await _controller.AddPaymentMethod(customerId, request);

        var created = result.Result.Should().BeOfType<CreatedResult>().Subject;
        var response = created.Value.Should().BeOfType<PaymentMethodResponse>().Subject;
        response.LastFourDigits.Should().Be("5678");
    }

    #endregion

    #region GetPaymentMethods

    [Fact]
    public async Task GetPaymentMethods_ReturnsListOfPaymentMethods()
    {
        var customerId = Guid.NewGuid();
        var methods = new List<PaymentMethod>
        {
            new()
            {
                Id = Guid.NewGuid(), CustomerId = customerId, Token = "tok_1",
                LastFourDigits = "1111", CardBrand = "Visa", ExpiryMonth = "12", ExpiryYear = "2030",
                CreatedAt = DateTime.UtcNow
            },
            new()
            {
                Id = Guid.NewGuid(), CustomerId = customerId, Token = "tok_2",
                LastFourDigits = "5678", CardBrand = "Mastercard", ExpiryMonth = "06", ExpiryYear = "2028",
                CreatedAt = DateTime.UtcNow
            }
        };
        _paymentMethodRepo.GetByCustomerId(customerId).Returns(methods);

        var result = await _controller.GetPaymentMethods(customerId);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeAssignableTo<List<PaymentMethodResponse>>().Subject;
        response.Should().HaveCount(2);
        response[0].Token.Should().Be("tok_1");
        response[1].Token.Should().Be("tok_2");
    }

    [Fact]
    public async Task GetPaymentMethods_NoMethods_ReturnsEmptyList()
    {
        var customerId = Guid.NewGuid();
        _paymentMethodRepo.GetByCustomerId(customerId)
            .Returns(new List<PaymentMethod>());

        var result = await _controller.GetPaymentMethods(customerId);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeAssignableTo<List<PaymentMethodResponse>>().Subject;
        response.Should().BeEmpty();
    }

    #endregion
}
