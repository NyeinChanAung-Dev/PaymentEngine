using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class CustomerRepository(PoeDbContext context) : ICustomerRepository
{
    public async Task<Customer> Create(Customer customer)
    {
        await context.Customers.AddAsync(customer);
        await context.SaveChangesAsync();
        return customer;
    }

    public async Task<Customer?> GetById(Guid id)
    {
        return await context.Customers.FindAsync(id);
    }
}