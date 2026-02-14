using FluentAssertions;
using FluentValidation.TestHelper;
using PaymentOrchestration.Api.DTOs;
using PaymentOrchestration.Api.Validators;

namespace PaymentOrchestration.UnitTests.Api;

public class ChargeRequestValidatorTests
{
    private readonly ChargeRequestValidator _validator = new();

    private static ChargeRequest ValidRequest() => new(
        Amount: 100m,
        Currency: "USD",
        PaymentMethodToken: "tok_abc123",
        CustomerId: Guid.NewGuid(),
        MerchantId: Guid.NewGuid(),
        IdempotencyKey: "idem-key-1",
        CustomerCountry: "US",
        PaymentMethodType: "card");

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        var result = _validator.TestValidate(ValidRequest());
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100.50)]
    public void Amount_MustBeGreaterThanZero(decimal amount)
    {
        var request = ValidRequest() with { Amount = amount };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Amount);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Currency_MustNotBeEmpty(string? currency)
    {
        var request = ValidRequest() with { Currency = currency! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Currency);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("ABCD")]
    public void Currency_MustBe2Or3Characters(string currency)
    {
        var request = ValidRequest() with { Currency = currency };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Currency);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USD")]
    public void Currency_ValidLengths_ShouldPass(string currency)
    {
        var request = ValidRequest() with { Currency = currency };
        var result = _validator.TestValidate(request);
        result.ShouldNotHaveValidationErrorFor(x => x.Currency);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void PaymentMethodToken_MustNotBeEmpty(string? token)
    {
        var request = ValidRequest() with { PaymentMethodToken = token! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.PaymentMethodToken);
    }

    [Fact]
    public void CustomerId_MustNotBeEmpty()
    {
        var request = ValidRequest() with { CustomerId = Guid.Empty };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.CustomerId);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void IdempotencyKey_MustNotBeEmpty(string? key)
    {
        var request = ValidRequest() with { IdempotencyKey = key! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }
}

public class RefundRequestValidatorTests
{
    private readonly RefundRequestValidator _validator = new();

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        var result = _validator.TestValidate(new RefundRequest(50m));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-99.99)]
    public void Amount_MustBeGreaterThanZero(decimal amount)
    {
        var result = _validator.TestValidate(new RefundRequest(amount));
        result.ShouldHaveValidationErrorFor(x => x.Amount);
    }
}

public class AddPaymentMethodRequestValidatorTests
{
    private readonly AddPaymentMethodRequestValidator _validator = new();

    private static AddPaymentMethodRequest ValidRequest() => new(
        CardNumber: "4111111111111111",
        CardBrand: "Visa",
        ExpiryMonth: "12",
        ExpiryYear: "2030");

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        var result = _validator.TestValidate(ValidRequest());
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void CardNumber_MustNotBeEmpty(string? cardNumber)
    {
        var request = ValidRequest() with { CardNumber = cardNumber! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.CardNumber);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901234567890")]
    [InlineData("abcdefghijklm")]
    public void CardNumber_MustBe13To19Digits(string cardNumber)
    {
        var request = ValidRequest() with { CardNumber = cardNumber };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.CardNumber);
    }

    [Theory]
    [InlineData("4111111111111")]
    [InlineData("4111111111111111")]
    [InlineData("4111111111111111111")]
    public void CardNumber_ValidLengths_ShouldPass(string cardNumber)
    {
        var request = ValidRequest() with { CardNumber = cardNumber };
        var result = _validator.TestValidate(request);
        result.ShouldNotHaveValidationErrorFor(x => x.CardNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void CardBrand_MustNotBeEmpty(string? brand)
    {
        var request = ValidRequest() with { CardBrand = brand! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.CardBrand);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void ExpiryMonth_MustNotBeEmpty(string? month)
    {
        var request = ValidRequest() with { ExpiryMonth = month! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ExpiryMonth);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void ExpiryYear_MustNotBeEmpty(string? year)
    {
        var request = ValidRequest() with { ExpiryYear = year! };
        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.ExpiryYear);
    }
}
