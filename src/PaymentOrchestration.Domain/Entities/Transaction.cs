using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; }
    public Guid MerchantId { get; set; }
    public Guid CustomerId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public TransactionStatus Status { get; set; }
    public string PaymentMethodToken { get; set; } = string.Empty;
    public string CustomerCountry { get; set; } = string.Empty;
    public string? PspIdUsed { get; set; }
    public string? PspTransactionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}