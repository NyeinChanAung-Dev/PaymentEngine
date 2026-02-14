namespace PaymentOrchestration.Application.PspConnectors;

public record PspRefundRequest(
    string MerchantPspCredentialId,
    string PspTransactionId,
    decimal Amount,
    string Currency,
    Dictionary<string, string> Metadata);
