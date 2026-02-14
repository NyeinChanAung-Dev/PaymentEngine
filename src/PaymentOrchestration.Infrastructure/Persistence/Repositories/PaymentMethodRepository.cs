using Microsoft.EntityFrameworkCore;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class PaymentMethodRepository(PoeDbContext context) : IPaymentMethodRepository
{
    public async Task<PaymentMethod> Create(PaymentMethod paymentMethod)
    {
        await context.PaymentMethods.AddAsync(paymentMethod);
        await context.SaveChangesAsync();
        return paymentMethod;
    }

    public async Task<IReadOnlyList<PaymentMethod>> GetByCustomerId(Guid customerId)
    {
        return await context.PaymentMethods
            .Where(pm => pm.CustomerId == customerId)
            .ToListAsync();
    }
}