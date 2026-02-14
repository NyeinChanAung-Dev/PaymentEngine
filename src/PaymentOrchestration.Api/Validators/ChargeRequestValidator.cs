using FluentValidation;
using PaymentOrchestration.Api.DTOs;

namespace PaymentOrchestration.Api.Validators;

public class ChargeRequestValidator : AbstractValidator<ChargeRequest>
{
    public ChargeRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("Amount must be greater than zero.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .WithMessage("Currency is required.")
            .Length(2, 3)
            .WithMessage("Currency must be 2 or 3 characters.");

        RuleFor(x => x.PaymentMethodToken)
            .NotEmpty()
            .WithMessage("PaymentMethodToken is required.");

        RuleFor(x => x.CustomerId)
            .NotEmpty()
            .WithMessage("CustomerId is required.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("IdempotencyKey is required.");
    }
}
