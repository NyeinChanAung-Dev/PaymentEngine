namespace PaymentOrchestration.Infrastructure.Configuration;

public class EncryptionKeyOptions
{
    private byte[]? _key;
    private string _keyBase64 = Convert.ToBase64String(new byte[32]);

    public string Key
    {
        get => _keyBase64;
        set
        {
            _keyBase64 = value;
            _key = Convert.FromBase64String(value);
        }
    }

    public byte[] GetKeyBytes() => _key ?? Convert.FromBase64String(_keyBase64);
}