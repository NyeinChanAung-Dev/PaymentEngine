namespace PaymentOrchestration.Domain.Entities;

public class MerchantPspConfig
{
    public Guid Id { get; set; }
    public Guid MerchantId { get; set; }
    public string PspId { get; set; } = string.Empty;
    public string EncryptedCredentials { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public decimal FeePercentage { get; set; }
    public decimal FeeFixed { get; set; }
}