using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using PaymentOrchestration.Api.Auth;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.UnitTests.Api;

public class ApiKeyAuthenticationHandlerTests
{
    private readonly IMerchantRepository _merchantRepository;

    public ApiKeyAuthenticationHandlerTests()
    {
        _merchantRepository = Substitute.For<IMerchantRepository>();
    }

    private async Task<ApiKeyAuthenticationHandler> CreateHandler(HttpContext httpContext)
    {
        var options = new ApiKeyAuthOptions();
        var optionsMonitor = Substitute.For<IOptionsMonitor<ApiKeyAuthOptions>>();
        optionsMonitor.Get(ApiKeyAuthOptions.Scheme).Returns(options);

        var loggerFactory = NullLoggerFactory.Instance;

        var handler = new ApiKeyAuthenticationHandler(
            optionsMonitor,
            loggerFactory,
            UrlEncoder.Default,
            _merchantRepository);

        var scheme = new AuthenticationScheme(ApiKeyAuthOptions.Scheme, null, typeof(ApiKeyAuthenticationHandler));
        await handler.InitializeAsync(scheme, httpContext);

        return handler;
    }

    private static DefaultHttpContext CreateHttpContext(string? apiKey = null)
    {
        var context = new DefaultHttpContext();
        if (apiKey is not null)
        {
            context.Request.Headers[ApiKeyAuthOptions.HeaderName] = apiKey;
        }
        return context;
    }

    [Fact]
    public async Task NoApiKeyHeader_ReturnsNoResult()
    {
        var context = CreateHttpContext();
        var handler = await CreateHandler(context);

        var result = await handler.AuthenticateAsync();

        result.Succeeded.Should().BeFalse();
        result.None.Should().BeTrue();
    }

    [Fact]
    public async Task EmptyApiKey_ReturnsFailure()
    {
        var context = CreateHttpContext(apiKey: "");
        var handler = await CreateHandler(context);

        var result = await handler.AuthenticateAsync();

        result.Succeeded.Should().BeFalse();
        result.None.Should().BeFalse();
        result.Failure!.Message.Should().Contain("empty");
    }

    [Fact]
    public async Task InvalidApiKey_ReturnsFailure()
    {
        var apiKey = "invalid-key-123";
        var hash = ApiKeyAuthenticationHandler.HashApiKey(apiKey);
        _merchantRepository.GetByApiKeyHash(hash).Returns((Merchant?)null);

        var context = CreateHttpContext(apiKey: apiKey);
        var handler = await CreateHandler(context);

        var result = await handler.AuthenticateAsync();

        result.Succeeded.Should().BeFalse();
        result.Failure!.Message.Should().Contain("Invalid");
    }

    [Fact]
    public async Task ValidApiKey_ReturnsSuccessWithMerchantIdClaim()
    {
        var merchantId = Guid.NewGuid();
        var apiKey = "valid-merchant-key";
        var hash = ApiKeyAuthenticationHandler.HashApiKey(apiKey);

        var merchant = new Merchant
        {
            Id = merchantId,
            Name = "Test Merchant",
            ApiKeyHash = hash
        };

        _merchantRepository.GetByApiKeyHash(hash).Returns(merchant);

        var context = CreateHttpContext(apiKey: apiKey);
        var handler = await CreateHandler(context);

        var result = await handler.AuthenticateAsync();

        result.Succeeded.Should().BeTrue();
        var principal = result.Principal!;
        principal.FindFirst("MerchantId")!.Value.Should().Be(merchantId.ToString());
        principal.FindFirst(ClaimTypes.Name)!.Value.Should().Be("Test Merchant");
    }

    [Fact]
    public void HashApiKey_ProducesDeterministicHash()
    {
        var apiKey = "test-key";
        var hash1 = ApiKeyAuthenticationHandler.HashApiKey(apiKey);
        var hash2 = ApiKeyAuthenticationHandler.HashApiKey(apiKey);

        hash1.Should().Be(hash2);
    }

    [Fact]
    public void HashApiKey_DifferentKeys_ProduceDifferentHashes()
    {
        var hash1 = ApiKeyAuthenticationHandler.HashApiKey("key-one");
        var hash2 = ApiKeyAuthenticationHandler.HashApiKey("key-two");

        hash1.Should().NotBe(hash2);
    }
}
