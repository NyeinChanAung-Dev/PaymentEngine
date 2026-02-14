using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface IPaymentMethodRepository
{
    Task<PaymentMethod> Create(PaymentMethod paymentMethod);
    Task<IReadOnlyList<PaymentMethod>> GetByCustomerId(Guid customerId);
}
