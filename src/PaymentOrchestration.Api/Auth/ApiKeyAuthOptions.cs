using Microsoft.AspNetCore.Authentication;

namespace PaymentOrchestration.Api.Auth;

public class ApiKeyAuthOptions : AuthenticationSchemeOptions
{
    public const string Scheme = "ApiKey";
    public const string HeaderName = "X-Api-Key";
}