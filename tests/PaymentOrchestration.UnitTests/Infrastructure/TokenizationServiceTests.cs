using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentAssertions;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class TokenizationServiceTests
{
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    private TokenizationService CreateService() => new(_key);

    [Fact]
    public void Tokenize_ShouldReturnTokenPrefixedWithTok()
    {
        var service = CreateService();
        var token = service.Tokenize("4111111111111111");

        token.Should().StartWith("tok_");
    }

    [Fact]
    public void Tokenize_ShouldNotResembleCardNumber()
    {
        var service = CreateService();
        var token = service.Tokenize("4111111111111111");

        // Token should not be a 16-digit numeric string
        var numericOnly = token.Replace("tok_", "");
        Regex.IsMatch(numericOnly, @"^\d{13,19}$").Should().BeFalse(
            "tokenized output must not resemble a card number");
    }

    [Fact]
    public void Detokenize_ShouldRecoverOriginalCardNumber()
    {
        var service = CreateService();
        var cardNumber = "4111111111111111";

        var token = service.Tokenize(cardNumber);
        var recovered = service.Detokenize(token);

        recovered.Should().Be(cardNumber);
    }

    [Theory]
    [InlineData("4111111111111111")]
    [InlineData("5500000000000004")]
    [InlineData("340000000000009")]
    [InlineData("6011000000000004")]
    [InlineData("3530111333300000")]
    public void RoundTrip_ShouldWorkForVariousCardFormats(string cardNumber)
    {
        var service = CreateService();

        var token = service.Tokenize(cardNumber);
        var recovered = service.Detokenize(token);

        recovered.Should().Be(cardNumber);
    }

    [Fact]
    public void Tokenize_SameCardNumber_ShouldProduceSameToken()
    {
        var service = CreateService();
        var cardNumber = "4111111111111111";

        var token1 = service.Tokenize(cardNumber);
        var token2 = service.Tokenize(cardNumber);

        token1.Should().Be(token2, "deterministic tokenization is required for deduplication");
    }

    [Fact]
    public void Tokenize_DifferentCardNumbers_ShouldProduceDifferentTokens()
    {
        var service = CreateService();

        var token1 = service.Tokenize("4111111111111111");
        var token2 = service.Tokenize("5500000000000004");

        token1.Should().NotBe(token2);
    }

    [Fact]
    public void Detokenize_InvalidPrefix_ShouldThrow()
    {
        var service = CreateService();

        var act = () => service.Detokenize("invalid_token");

        act.Should().Throw<ArgumentException>()
            .WithMessage("*tok_*");
    }

    [Fact]
    public void Tokenize_EmptyString_ShouldThrow()
    {
        var service = CreateService();

        var act = () => service.Tokenize("");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Detokenize_EmptyString_ShouldThrow()
    {
        var service = CreateService();

        var act = () => service.Detokenize("");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_InvalidKeyLength_ShouldThrow()
    {
        var act = () => new TokenizationService(new byte[16]);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*256 bits*");
    }
}