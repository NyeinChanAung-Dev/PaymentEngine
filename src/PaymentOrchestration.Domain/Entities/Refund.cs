namespace PaymentOrchestration.Domain.Entities;

public class Refund
{
    public Guid Id { get; set; }
    public Guid OriginalTransactionId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? PspRefundId { get; set; }
    public DateTime CreatedAt { get; set; }
}