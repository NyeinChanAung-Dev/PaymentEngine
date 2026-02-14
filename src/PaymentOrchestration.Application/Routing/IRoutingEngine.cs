namespace PaymentOrchestration.Application.Routing;

public interface IRoutingEngine
{
    Task<RoutingResult> Route(RoutingContext context);
}
