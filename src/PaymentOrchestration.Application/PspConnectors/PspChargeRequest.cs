namespace PaymentOrchestration.Application.PspConnectors;

public record PspChargeRequest(
    string MerchantPspCredentialId,
    decimal Amount,
    string Currency,
    string TokenizedCard,
    Dictionary<string, string> Metadata);
