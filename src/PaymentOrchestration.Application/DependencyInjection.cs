using Microsoft.Extensions.DependencyInjection;
using PaymentOrchestration.Application.Orchestration;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Application.Routing.Strategies;

namespace PaymentOrchestration.Application;

public static class DependencyInjection
{
    public static void AddApplication(this IServiceCollection services)
    {
        // Orchestration
        services.AddScoped<IOrchestrationService, OrchestrationService>();
        services.AddScoped<ICascadingPspExecutor, CascadingPspExecutor>();

        // Routing
        services.AddScoped<MerchantRuleRoutingStrategy>();
        services.AddScoped<AlgorithmRoutingStrategy>();
        services.AddScoped<IRoutingEngine, RoutingEngine>();
    }
}