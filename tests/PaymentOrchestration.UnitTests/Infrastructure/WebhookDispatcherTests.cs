using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class WebhookDispatcherTests
{
    private readonly ILogger<WebhookDispatcher> _logger = Substitute.For<ILogger<WebhookDispatcher>>();

    private static WebhookPayload CreatePayload() => new(
        EventId: Guid.NewGuid(),
        EventType: "payment.succeeded",
        TransactionId: Guid.NewGuid(),
        Status: "Succeeded",
        Timestamp: DateTime.UtcNow,
        Data: new Dictionary<string, object> { ["amount"] = 100m });

    private static MerchantWebhookConfig CreateConfig() => new(
        CallbackUrl: "https://merchant.example.com/webhook",
        WebhookSecret: "test-secret-key-123");

    [Fact]
    public void ComputeSignature_Returns_Valid_HmacSha256_Hex()
    {
        var body = """{"test":"value"}""";
        var secret = "my-secret";

        var result = WebhookDispatcher.ComputeSignature(body, secret);

        // Verify independently
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(keyBytes, bodyBytes));

        result.Should().Be(expected);
    }

    [Fact]
    public void ComputeSignature_Different_Secrets_Produce_Different_Signatures()
    {
        var body = """{"event":"test"}""";

        var sig1 = WebhookDispatcher.ComputeSignature(body, "secret-a");
        var sig2 = WebhookDispatcher.ComputeSignature(body, "secret-b");

        sig1.Should().NotBe(sig2);
    }

    [Fact]
    public async Task Dispatch_Successful_Sends_Post_With_Signature_Header()
    {
        var payload = CreatePayload();
        var config = CreateConfig();
        var expectedJson = JsonSerializer.Serialize(payload);
        var expectedSignature = WebhookDispatcher.ComputeSignature(expectedJson, config.WebhookSecret);

        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new TestHttpMessageHandler(async req =>
        {
            capturedRequest = req;
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var factory = CreateFactory(handler);
        var dispatcher = new WebhookDispatcher(factory, _logger, Options.Create(new AppSettings()));

        await dispatcher.Dispatch(payload, config);

        capturedRequest.Should().NotBeNull();
        capturedRequest!.Method.Should().Be(HttpMethod.Post);
        capturedRequest.RequestUri!.ToString().Should().Be(config.CallbackUrl);
        capturedRequest.Headers.GetValues("X-Webhook-Signature").Should().ContainSingle().Which.Should().Be(expectedSignature);
        capturedRequest.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
        capturedBody.Should().Be(expectedJson);
    }

    [Fact]
    public async Task Dispatch_Retries_On_Failure_Then_Succeeds()
    {
        var callCount = 0;
        var handler = new TestHttpMessageHandler(_ =>
        {
            callCount++;
            return Task.FromResult(callCount < 3
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK));
        });

        var factory = CreateFactory(handler);
        var options = new WebhookDispatcherOptions
        {
            MaxRetryAttempts = 3,
            InitialRetryDelaySeconds = 0 // fast for tests
        };
        var dispatcher = new WebhookDispatcher(factory, _logger, Options.Create(new AppSettings { WebhookDispatcher = options }));

        await dispatcher.Dispatch(CreatePayload(), CreateConfig());

        callCount.Should().Be(3); // 2 failures + 1 success
    }

    [Fact]
    public async Task Dispatch_Retries_On_Exception_Then_Succeeds()
    {
        var callCount = 0;
        var handler = new TestHttpMessageHandler(_ =>
        {
            callCount++;
            if (callCount < 2)
                throw new HttpRequestException("Connection refused");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        var factory = CreateFactory(handler);
        var options = new WebhookDispatcherOptions
        {
            MaxRetryAttempts = 3,
            InitialRetryDelaySeconds = 0
        };
        var dispatcher = new WebhookDispatcher(factory, _logger, Options.Create(new AppSettings { WebhookDispatcher = options }));

        await dispatcher.Dispatch(CreatePayload(), CreateConfig());

        callCount.Should().Be(2); // 1 exception + 1 success
    }

    [Fact]
    public async Task Dispatch_Exhausts_All_Retries_On_Persistent_Failure()
    {
        var callCount = 0;
        var handler = new TestHttpMessageHandler(_ =>
        {
            callCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        });

        var factory = CreateFactory(handler);
        var options = new WebhookDispatcherOptions
        {
            MaxRetryAttempts = 3,
            InitialRetryDelaySeconds = 0
        };
        var dispatcher = new WebhookDispatcher(factory, _logger, Options.Create(new AppSettings { WebhookDispatcher = options }));

        await dispatcher.Dispatch(CreatePayload(), CreateConfig());

        // 1 initial + 3 retries = 4 total attempts
        callCount.Should().Be(4);
    }

    private static IHttpClientFactory CreateFactory(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("Webhook").Returns(new HttpClient(handler));
        return factory;
    }

    private class TestHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public TestHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request);
    }
}