using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Application.Messaging;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Persistence;
using PaymentOrchestration.Infrastructure.Persistence.Repositories;
using PaymentOrchestration.Infrastructure.PspConnectors;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.Infrastructure;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public void AddInfrastructure(IConfiguration configuration)
        {
            services.Configure<AppSettings>(configuration.GetSection("AppSettings"));
            services.AddPersistence(configuration);
            services.AddRepositories();
            services.AddInfrastructureServices();
            services.AddPspConnectors();
            services.AddBackgroundServices();
        }

        private void AddPersistence(IConfiguration configuration)
        {
            services.AddDbContext<PoeDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));
        }

        private void AddRepositories()
        {
            services.AddScoped<ITransactionRepository, TransactionRepository>();
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            services.AddScoped<IPaymentMethodRepository, PaymentMethodRepository>();
            services.AddScoped<IMerchantRepository, MerchantRepository>();
            services.AddScoped<IOutboxEventRepository, OutboxEventRepository>();
            services.AddScoped<IIdempotencyRepository, IdempotencyRepository>();
            services.AddScoped<IRefundRepository, RefundRepository>();
        }

        private void AddInfrastructureServices()
        {
            services.AddScoped<IAuditLogger, AuditLogger>();
            services.AddScoped<ITokenizationService>(sp =>
            {
                var appSettings = sp.GetRequiredService<IOptions<AppSettings>>();
                return new TokenizationService(appSettings.Value.Encryption.GetKeyBytes());
            });
            services.AddScoped<IFraudDetectionService, FraudDetectionService>();
            services.AddScoped<IWebhookDispatcher, WebhookDispatcher>();
            services.AddScoped<IMessageBus, InMemoryMessageBus>();
            services.AddSingleton<IPspPerformanceDataProvider, StubPspPerformanceDataProvider>();
            services.AddHttpClient("Webhook");
        }

        private void AddPspConnectors()
        {
            services.AddSingleton<CircuitBreakerStateProvider>();
            services.AddSingleton<ICircuitBreakerStateProvider>(sp =>
                sp.GetRequiredService<CircuitBreakerStateProvider>());

            services.AddSingleton<StubPspConnector>(sp =>
            {
                var connector = new StubPspConnector();
                connector.SetCircuitBreaker(sp.GetRequiredService<CircuitBreakerStateProvider>());
                return connector;
            });

            services.AddSingleton<IReadOnlyDictionary<string, IPspConnector>>(sp =>
            {
                var stub = sp.GetRequiredService<StubPspConnector>();
                return new Dictionary<string, IPspConnector>(StringComparer.OrdinalIgnoreCase)
                {
                    [stub.PspId] = stub
                };
            });
        }

        private void AddBackgroundServices()
        {
            services.AddHostedService<OutboxEventProcessor>();
        }
    }
}