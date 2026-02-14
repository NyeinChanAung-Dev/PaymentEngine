namespace PaymentOrchestration.Domain.Services;

public interface ITokenizationService
{
    string Tokenize(string cardNumber);
    string Detokenize(string token);
}
