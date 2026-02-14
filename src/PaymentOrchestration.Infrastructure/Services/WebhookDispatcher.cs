using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;

namespace PaymentOrchestration.Infrastructure.Services;

public class WebhookDispatcher(
    IHttpClientFactory httpClientFactory,
    ILogger<WebhookDispatcher> logger,
    IOptions<AppSettings> appSettings) : IWebhookDispatcher
{
    private readonly WebhookDispatcherOptions _options = appSettings.Value.WebhookDispatcher;
    public async Task Dispatch(WebhookPayload payload, MerchantWebhookConfig config)
    {
        var jsonBody = JsonSerializer.Serialize(payload);
        var signature = ComputeSignature(jsonBody, config.WebhookSecret);
        using var client = httpClientFactory.CreateClient("Webhook");

        for (var attempt = 0; attempt <= _options.MaxRetryAttempts; attempt++)
        {
            try
            {
                if (attempt > 0)
                {
                    var delay = _options.InitialRetryDelay * Math.Pow(2, attempt - 1);
                    logger.LogInformation(
                        "Webhook delivery retry {Attempt}/{MaxRetries} for event {EventId}, waiting {Delay}ms",
                        attempt, _options.MaxRetryAttempts, payload.EventId, delay.TotalMilliseconds);
                    await Task.Delay(delay);
                }

                using var request = new HttpRequestMessage(HttpMethod.Post, config.CallbackUrl);
                request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                request.Headers.Add("X-Webhook-Signature", signature);

                using var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    logger.LogInformation(
                        "Webhook delivered successfully for event {EventId} to {Url}",
                        payload.EventId, config.CallbackUrl);
                    return;
                }

                logger.LogWarning(
                    "Webhook delivery failed for event {EventId} with status {StatusCode}",
                    payload.EventId, (int)response.StatusCode);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex, "Webhook delivery exception for event {EventId} on attempt {Attempt}",
                    payload.EventId, attempt);
            }
        }

        logger.LogError(
            "Webhook delivery exhausted all {MaxRetries} retries for event {EventId} to {Url}",
            _options.MaxRetryAttempts, payload.EventId, config.CallbackUrl);
    }

    public static string ComputeSignature(string jsonBody, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var bodyBytes = Encoding.UTF8.GetBytes(jsonBody);
        var hash = HMACSHA256.HashData(keyBytes, bodyBytes);
        return Convert.ToHexStringLower(hash);
    }
}