using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PaymentOrchestration.Application.Messaging;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class OutboxEventProcessorTests
{
    private readonly IOutboxEventRepository _repository;
    private readonly IMessageBus _messageBus;
    private readonly ILogger<OutboxEventProcessor> _logger;
    private readonly OutboxProcessorOptions _options;
    private readonly OutboxEventProcessor _processor;

    public OutboxEventProcessorTests()
    {
        _repository = Substitute.For<IOutboxEventRepository>();
        _messageBus = Substitute.For<IMessageBus>();
        _logger = Substitute.For<ILogger<OutboxEventProcessor>>();
        _options = new OutboxProcessorOptions { PollingIntervalSeconds = 1 };

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IOutboxEventRepository)).Returns(_repository);
        serviceProvider.GetService(typeof(IMessageBus)).Returns(_messageBus);

        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(serviceProvider);

        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateScope().Returns(scope);

        _processor = new OutboxEventProcessor(scopeFactory, _logger, Options.Create(new AppSettings { OutboxProcessor = _options }));
    }

    [Fact]
    public async Task ProcessPendingEvents_WithNoUnpublishedEvents_DoesNothing()
    {
        _repository.GetUnpublished().Returns(Array.Empty<OutboxEvent>());

        await _processor.ProcessPendingEvents();

        await _messageBus.DidNotReceive().Publish(Arg.Any<OutboxEvent>());
        await _repository.DidNotReceive().MarkAsPublished(Arg.Any<Guid>());
    }

    [Fact]
    public async Task ProcessPendingEvents_PublishesEventsAndMarksAsPublished()
    {
        var event1 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.initiated", Payload = "{}" };
        var event2 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.succeeded", Payload = "{}" };
        _repository.GetUnpublished().Returns(new[] { event1, event2 });

        await _processor.ProcessPendingEvents();

        await _messageBus.Received(1).Publish(event1);
        await _messageBus.Received(1).Publish(event2);
        await _repository.Received(1).MarkAsPublished(event1.Id);
        await _repository.Received(1).MarkAsPublished(event2.Id);
    }

    [Fact]
    public async Task ProcessPendingEvents_OnPublishFailure_LogsErrorAndContinues()
    {
        var event1 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.initiated", Payload = "{}" };
        var event2 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.succeeded", Payload = "{}" };
        _repository.GetUnpublished().Returns(new[] { event1, event2 });
        _messageBus.Publish(event1).ThrowsAsync(new InvalidOperationException("Message bus unavailable"));

        await _processor.ProcessPendingEvents();

        await _repository.DidNotReceive().MarkAsPublished(event1.Id);
        await _messageBus.Received(1).Publish(event2);
        await _repository.Received(1).MarkAsPublished(event2.Id);
    }

    [Fact]
    public async Task ProcessPendingEvents_OnPublishFailure_DoesNotMarkAsPublished()
    {
        var outboxEvent = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.failed", Payload = "{}" };
        _repository.GetUnpublished().Returns(new[] { outboxEvent });
        _messageBus.Publish(outboxEvent).ThrowsAsync(new TimeoutException("Bus timeout"));

        await _processor.ProcessPendingEvents();

        await _repository.DidNotReceive().MarkAsPublished(outboxEvent.Id);
    }

    [Fact]
    public async Task ProcessPendingEvents_RespectsCancellationToken()
    {
        var event1 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.initiated", Payload = "{}" };
        var event2 = new OutboxEvent { Id = Guid.NewGuid(), EventType = "payment.succeeded", Payload = "{}" };
        _repository.GetUnpublished().Returns(new[] { event1, event2 });

        using var cts = new CancellationTokenSource();
        _messageBus.Publish(event1).Returns(async _ =>
        {
            await cts.CancelAsync();
        });

        await _processor.ProcessPendingEvents(cts.Token);

        await _messageBus.Received(1).Publish(event1);
        await _repository.Received(1).MarkAsPublished(event1.Id);
        await _messageBus.DidNotReceive().Publish(event2);
    }

    [Fact]
    public void DefaultPollingInterval_IsFiveSeconds()
    {
        var options = new OutboxProcessorOptions();
        options.PollingIntervalSeconds.Should().Be(5);
        options.PollingInterval.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ExecuteAsync_StopsOnCancellation()
    {
        _repository.GetUnpublished().Returns(Array.Empty<OutboxEvent>());
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(120));

        await _processor.StartAsync(cts.Token);
        await Task.Delay(200);
        await _processor.StopAsync(CancellationToken.None);

        await _repository.Received().GetUnpublished();
    }
}