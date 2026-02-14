using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;

namespace PaymentOrchestration.Application.Orchestration;

public interface ICascadingPspExecutor
{
    Task<CascadeResult> ExecuteWithCascade(
        Guid transactionId,
        RoutingResult routingResult,
        PspChargeRequest chargeRequest,
        IReadOnlyDictionary<string, IPspConnector> connectors);
}
