using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Api.Middleware;

public class IdempotencyMiddleware(IIdempotencyRepository idempotencyRepository) : IMiddleware
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string ChargeEndpoint = "/v1/payments/charge";

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (!IsChargeRequest(context.Request))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(IdempotencyKeyHeader, out var keyValues)
            || string.IsNullOrWhiteSpace(keyValues.ToString()))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { error = "Idempotency-Key header is required for charge requests." });
            return;
        }

        var idempotencyKey = keyValues.ToString();

        var existing = await idempotencyRepository.GetByKey(idempotencyKey);
        if (existing is not null && existing.ExpiresAt > DateTime.UtcNow)
        {
            context.Response.StatusCode = existing.StatusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(existing.ResponseBody);
            return;
        }

        await next(context);
    }

    private static bool IsChargeRequest(HttpRequest request)
    {
        return request.Method.Equals(HttpMethods.Post, StringComparison.OrdinalIgnoreCase)
            && request.Path.Equals(ChargeEndpoint, StringComparison.OrdinalIgnoreCase);
    }
}