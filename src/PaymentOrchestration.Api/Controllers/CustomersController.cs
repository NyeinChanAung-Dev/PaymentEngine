using Microsoft.AspNetCore.Mvc;
using PaymentOrchestration.Api.DTOs;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;

namespace PaymentOrchestration.Api.Controllers;

[ApiController]
[Route("v1/customers")]
public class CustomersController(
    IPaymentMethodRepository paymentMethodRepository,
    ITokenizationService tokenizationService) : ControllerBase
{
    [HttpPost("{customerId}/payment-methods")]
    public async Task<ActionResult<PaymentMethodResponse>> AddPaymentMethod(
        Guid customerId, [FromBody] AddPaymentMethodRequest request)
    {
        var token = tokenizationService.Tokenize(request.CardNumber);
        var lastFour = request.CardNumber.Length >= 4
            ? request.CardNumber[^4..]
            : request.CardNumber;

        var paymentMethod = new PaymentMethod
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            Token = token,
            LastFourDigits = lastFour,
            CardBrand = request.CardBrand,
            ExpiryMonth = request.ExpiryMonth,
            ExpiryYear = request.ExpiryYear,
            CreatedAt = DateTime.UtcNow
        };

        var created = await paymentMethodRepository.Create(paymentMethod);

        return Created($"v1/customers/{customerId}/payment-methods", new PaymentMethodResponse(
            created.Id,
            created.Token,
            created.LastFourDigits,
            created.CardBrand,
            created.ExpiryMonth,
            created.ExpiryYear));
    }

    [HttpGet("{customerId}/payment-methods")]
    public async Task<ActionResult<List<PaymentMethodResponse>>> GetPaymentMethods(Guid customerId)
    {
        var methods = await paymentMethodRepository.GetByCustomerId(customerId);

        var response = methods.Select(m => new PaymentMethodResponse(
            m.Id,
            m.Token,
            m.LastFourDigits,
            m.CardBrand,
            m.ExpiryMonth,
            m.ExpiryYear)).ToList();

        return Ok(response);
    }
}