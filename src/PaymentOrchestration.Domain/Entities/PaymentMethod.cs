namespace PaymentOrchestration.Domain.Entities;

public class PaymentMethod
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string Token { get; set; } = string.Empty;
    public string LastFourDigits { get; set; } = string.Empty;
    public string CardBrand { get; set; } = string.Empty;
    public string ExpiryMonth { get; set; } = string.Empty;
    public string ExpiryYear { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}