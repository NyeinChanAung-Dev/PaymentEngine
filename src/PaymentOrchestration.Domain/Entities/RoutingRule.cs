namespace PaymentOrchestration.Domain.Entities;

public class RoutingRule
{
    public Guid Id { get; set; }
    public Guid MerchantId { get; set; }
    public int Priority { get; set; }
    public string? Currency { get; set; }
    public string? Country { get; set; }
    public string? PaymentMethodType { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public string TargetPspId { get; set; } = string.Empty;
}