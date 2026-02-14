using PaymentOrchestration.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPaymentOrchestration(builder.Configuration);

var app = builder.Build();

app.ConfigurePipeline();

app.Run();