using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PaymentOrchestration.Api.Auth;
using PaymentOrchestration.Api.Middleware;
using PaymentOrchestration.Application;
using PaymentOrchestration.Infrastructure;
using Scalar.AspNetCore;

namespace PaymentOrchestration.Api;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public void AddPaymentOrchestration(IConfiguration configuration)
        {
            // Layer registrations — each layer owns its own DI
            services.AddApplication();
            services.AddInfrastructure(configuration);

            // API-layer concerns
            services.AddControllersAndValidation();
            services.AddAuthenticationAndAuthorization(configuration);
            services.AddIdempotency();
            services.AddMerchantRateLimiting();
        }

        private void AddControllersAndValidation()
        {
            services.AddControllers();
            services.AddOpenApi();
            services.AddValidatorsFromAssemblyContaining<Program>();
            services.AddFluentValidationAutoValidation();
        }

        private void AddAuthenticationAndAuthorization(IConfiguration configuration)
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = "MultiAuth";
                    options.DefaultChallengeScheme = "MultiAuth";
                })
                .AddScheme<ApiKeyAuthOptions, ApiKeyAuthenticationHandler>(
                    ApiKeyAuthOptions.Scheme, _ => { })
                .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var jwtKey = configuration["AppSettings:Jwt:Key"]
                                 ?? "default-dev-key-at-least-32-chars!!";
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = configuration["AppSettings:Jwt:Issuer"] ?? "PaymentOrchestration",
                        ValidAudience = configuration["AppSettings:Jwt:Audience"] ?? "PaymentOrchestration",
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(jwtKey))
                    };
                })
                .AddPolicyScheme("MultiAuth", "API Key or JWT", options =>
                {
                    options.ForwardDefaultSelector = context =>
                    {
                        if (context.Request.Headers.ContainsKey(ApiKeyAuthOptions.HeaderName))
                            return ApiKeyAuthOptions.Scheme;
                        return JwtBearerDefaults.AuthenticationScheme;
                    };
                });

            services.AddAuthorization(options =>
            {
                options.AddPolicy("MerchantAccess", policy =>
                    policy.RequireClaim("MerchantId"));
            });
        }

        private void AddIdempotency()
        {
            services.AddScoped<IdempotencyMiddleware>();
        }

        private void AddMerchantRateLimiting()
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(
                            MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)retryAfter.TotalSeconds).ToString();
                    }
                    else
                    {
                        context.HttpContext.Response.Headers.RetryAfter = "60";
                    }

                    context.HttpContext.Response.StatusCode =
                        StatusCodes.Status429TooManyRequests;
                    await context.HttpContext.Response.WriteAsync(
                        "Rate limit exceeded. Try again later.", cancellationToken);
                };

                options.AddPolicy("PerMerchant", httpContext =>
                {
                    var merchantId = httpContext.User.FindFirst("MerchantId")?.Value
                                     ?? "anonymous";

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        merchantId, _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = 100,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0
                        });
                });
            });
        }
    }

    public static WebApplication ConfigurePipeline(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseMiddleware<IdempotencyMiddleware>();
        app.MapControllers().RequireRateLimiting("PerMerchant");

        return app;
    }
}