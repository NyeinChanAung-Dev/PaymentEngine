using FluentValidation;
using PaymentOrchestration.Api.DTOs;

namespace PaymentOrchestration.Api.Validators;

public class AddPaymentMethodRequestValidator : AbstractValidator<AddPaymentMethodRequest>
{
    public AddPaymentMethodRequestValidator()
    {
        RuleFor(x => x.CardNumber)
            .NotEmpty()
            .WithMessage("CardNumber is required.")
            .Matches(@"^\d{13,19}$")
            .WithMessage("CardNumber must be between 13 and 19 digits.");

        RuleFor(x => x.CardBrand)
            .NotEmpty()
            .WithMessage("CardBrand is required.");

        RuleFor(x => x.ExpiryMonth)
            .NotEmpty()
            .WithMessage("ExpiryMonth is required.");

        RuleFor(x => x.ExpiryYear)
            .NotEmpty()
            .WithMessage("ExpiryYear is required.");
    }
}
