using FluentValidation;
using PaymentOrchestration.Api.DTOs;

namespace PaymentOrchestration.Api.Validators;

public class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("Amount must be greater than zero.");
    }
}
