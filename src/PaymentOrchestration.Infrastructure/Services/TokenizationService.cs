using System.Security.Cryptography;
using System.Text;
using PaymentOrchestration.Domain.Services;

namespace PaymentOrchestration.Infrastructure.Services;

public class TokenizationService : ITokenizationService
{
    private const string TokenPrefix = "tok_";
    private readonly byte[] _key;
    private readonly byte[] _fixedIv;

    public TokenizationService(byte[] encryptionKey)
    {
        if (encryptionKey.Length != 32)
            throw new ArgumentException("Encryption key must be 256 bits (32 bytes).", nameof(encryptionKey));

        _key = encryptionKey;
        // Derive a fixed IV from the key so that the same card number always produces the same token.
        // Use SHA-256 of the key and take the first 16 bytes as the IV.
        _fixedIv = SHA256.HashData(encryptionKey)[..16];
    }

    public string Tokenize(string cardNumber)
    {
        if (string.IsNullOrEmpty(cardNumber))
            throw new ArgumentException("Card number cannot be null or empty.", nameof(cardNumber));

        using var aes = Aes.Create();
        aes.Key = _key;
        aes.IV = _fixedIv;

        using var encryptor = aes.CreateEncryptor();
        var plaintextBytes = Encoding.UTF8.GetBytes(cardNumber);
        var cipherBytes = encryptor.TransformFinalBlock(plaintextBytes, 0, plaintextBytes.Length);

        return TokenPrefix + Convert.ToBase64String(cipherBytes);
    }

    public string Detokenize(string token)
    {
        if (string.IsNullOrEmpty(token))
            throw new ArgumentException("Token cannot be null or empty.", nameof(token));

        if (!token.StartsWith(TokenPrefix))
            throw new ArgumentException("Invalid token format. Token must start with 'tok_'.", nameof(token));

        var base64 = token[TokenPrefix.Length..];
        var cipherBytes = Convert.FromBase64String(base64);

        using var aes = Aes.Create();
        aes.Key = _key;
        aes.IV = _fixedIv;

        using var decryptor = aes.CreateDecryptor();
        var plaintextBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}