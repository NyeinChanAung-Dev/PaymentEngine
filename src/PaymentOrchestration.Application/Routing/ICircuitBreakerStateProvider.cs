namespace PaymentOrchestration.Application.Routing;

public interface ICircuitBreakerStateProvider
{
    bool IsOpen(string pspId);
}
