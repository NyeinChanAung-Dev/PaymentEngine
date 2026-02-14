using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Routing;

public record RoutingContext(
    Transaction Transaction,
    MerchantConfiguration MerchantConfig,
    string Currency,
    decimal Amount,
    string CustomerCountry,
    string PaymentMethodType);
