namespace PaymentOrchestration.Application.Routing;

public interface IRoutingStrategy
{
    Task<IReadOnlyList<PspCandidate>> Evaluate(RoutingContext context);
}
