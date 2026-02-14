using FluentAssertions;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using PaymentOrchestration.Api.Middleware;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;
using System.Text.Json;

namespace PaymentOrchestration.UnitTests.Api;

public class IdempotencyMiddlewareTests
{
    private readonly IIdempotencyRepository _repository = Substitute.For<IIdempotencyRepository>();
    private readonly IdempotencyMiddleware _middleware;
    private bool _nextCalled;

    public IdempotencyMiddlewareTests()
    {
        _middleware = new IdempotencyMiddleware(_repository);
    }

    private (HttpContext context, MemoryStream body) CreateContext(string method, string path, string? idempotencyKey = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        if (idempotencyKey is not null)
            context.Request.Headers["Idempotency-Key"] = idempotencyKey;

        var body = new MemoryStream();
        context.Response.Body = body;
        return (context, body);
    }

    private Task NextDelegate(HttpContext ctx)
    {
        _nextCalled = true;
        return Task.CompletedTask;
    }

    [Fact]
    public async Task NonChargeRequest_PassesThrough()
    {
        var (context, _) = CreateContext("GET", "/v1/payments/123/status");

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeTrue();
        await _repository.DidNotReceive().GetByKey(Arg.Any<string>());
    }

    [Fact]
    public async Task PostToOtherEndpoint_PassesThrough()
    {
        var (context, _) = CreateContext("POST", "/v1/payments/123/refund", "key-1");

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task ChargeWithoutIdempotencyKey_Returns400()
    {
        var (context, body) = CreateContext("POST", "/v1/payments/charge");

        await _middleware.InvokeAsync(context, NextDelegate);

        context.Response.StatusCode.Should().Be(400);
        _nextCalled.Should().BeFalse();

        body.Seek(0, SeekOrigin.Begin);
        var responseText = await new StreamReader(body).ReadToEndAsync();
        responseText.Should().Contain("Idempotency-Key header is required");
    }

    [Fact]
    public async Task ChargeWithEmptyIdempotencyKey_Returns400()
    {
        var (context, body) = CreateContext("POST", "/v1/payments/charge", "");

        await _middleware.InvokeAsync(context, NextDelegate);

        context.Response.StatusCode.Should().Be(400);
        _nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task ChargeWithWhitespaceIdempotencyKey_Returns400()
    {
        var (context, _) = CreateContext("POST", "/v1/payments/charge", "   ");

        await _middleware.InvokeAsync(context, NextDelegate);

        context.Response.StatusCode.Should().Be(400);
        _nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task ChargeWithNewKey_PassesThrough()
    {
        var (context, _) = CreateContext("POST", "/v1/payments/charge", "new-key");
        _repository.GetByKey("new-key").Returns((IdempotencyRecord?)null);

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task ChargeWithExistingNonExpiredKey_ReturnsCachedResponse()
    {
        var cachedBody = JsonSerializer.Serialize(new { transactionId = Guid.NewGuid(), status = "Pending" });
        var record = new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = "existing-key",
            ResponseBody = cachedBody,
            StatusCode = 200,
            CreatedAt = DateTime.UtcNow.AddMinutes(-30),
            ExpiresAt = DateTime.UtcNow.AddHours(23)
        };
        _repository.GetByKey("existing-key").Returns(record);

        var (context, body) = CreateContext("POST", "/v1/payments/charge", "existing-key");

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeFalse();
        context.Response.StatusCode.Should().Be(200);

        body.Seek(0, SeekOrigin.Begin);
        var responseText = await new StreamReader(body).ReadToEndAsync();
        responseText.Should().Be(cachedBody);
    }

    [Fact]
    public async Task ChargeWithExpiredKey_PassesThrough()
    {
        var record = new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = "expired-key",
            ResponseBody = "{}",
            StatusCode = 200,
            CreatedAt = DateTime.UtcNow.AddHours(-25),
            ExpiresAt = DateTime.UtcNow.AddHours(-1)
        };
        _repository.GetByKey("expired-key").Returns(record);

        var (context, _) = CreateContext("POST", "/v1/payments/charge", "expired-key");

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task CachedResponse_PreservesOriginalStatusCode()
    {
        var record = new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = "key-400",
            ResponseBody = "{\"error\":\"bad request\"}",
            StatusCode = 400,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24)
        };
        _repository.GetByKey("key-400").Returns(record);

        var (context, body) = CreateContext("POST", "/v1/payments/charge", "key-400");

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeFalse();
        context.Response.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ChargeEndpoint_CaseInsensitive()
    {
        var (context, _) = CreateContext("POST", "/V1/Payments/Charge", "key-1");
        _repository.GetByKey("key-1").Returns((IdempotencyRecord?)null);

        await _middleware.InvokeAsync(context, NextDelegate);

        _nextCalled.Should().BeTrue();
        await _repository.Received(1).GetByKey("key-1");
    }
}
