using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface ICustomerRepository
{
    Task<Customer> Create(Customer customer);
    Task<Customer?> GetById(Guid id);
}
