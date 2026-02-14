namespace PaymentOrchestration.Domain.Entities;

public class TransactionAttempt
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public string PspId { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public string ResponseCode { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public int LatencyMs { get; set; }
    public DateTime AttemptedAt { get; set; }
}