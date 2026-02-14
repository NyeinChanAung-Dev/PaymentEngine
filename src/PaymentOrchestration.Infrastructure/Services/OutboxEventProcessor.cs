using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Application.Messaging;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Infrastructure.Configuration;

namespace PaymentOrchestration.Infrastructure.Services;

public class OutboxEventProcessor(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxEventProcessor> logger,
    IOptions<AppSettings> appSettings) : BackgroundService
{
    private readonly OutboxProcessorOptions _options = appSettings.Value.OutboxProcessor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessPendingEvents(stoppingToken);
            await Task.Delay(_options.PollingInterval, stoppingToken);
        }
    }

    public async Task ProcessPendingEvents(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var outboxEventRepository = scope.ServiceProvider.GetRequiredService<IOutboxEventRepository>();
        var messageBus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        var unpublishedEvents = await outboxEventRepository.GetUnpublished();

        foreach (var outboxEvent in unpublishedEvents)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                await messageBus.Publish(outboxEvent);
                await outboxEventRepository.MarkAsPublished(outboxEvent.Id);
                logger.LogInformation("Published outbox event {EventId} of type {EventType}", outboxEvent.Id, outboxEvent.EventType);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to publish outbox event {EventId}. Will retry on next poll cycle.", outboxEvent.Id);
            }
        }
    }
}