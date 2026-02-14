using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Domain.Services;

public interface IFraudDetectionService
{
    Task<FraudCheckResult> Evaluate(FraudCheckContext context);
}

public record FraudCheckContext(
    Guid CustomerId,
    decimal Amount,
    string Currency,
    string CustomerCountry,
    string IpAddress,
    string PaymentMethodToken);

public record FraudCheckResult(
    bool IsSuspicious,
    FraudAction RecommendedAction,
    List<string> TriggeredRules);
