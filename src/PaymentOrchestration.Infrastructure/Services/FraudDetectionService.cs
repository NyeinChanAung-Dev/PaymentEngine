using Microsoft.Extensions.Options;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;

namespace PaymentOrchestration.Infrastructure.Services;

public class FraudDetectionService(
    ITransactionRepository transactionRepository,
    IOptions<AppSettings> appSettings) : IFraudDetectionService
{
    private readonly FraudDetectionOptions _options = appSettings.Value.FraudDetection;
    public async Task<FraudCheckResult> Evaluate(FraudCheckContext context)
    {
        var triggeredRules = new List<string>();

        // Velocity check: count recent transactions in the configured window
        var since = DateTime.UtcNow - _options.VelocityWindow;
        var recentTransactions = await transactionRepository.GetRecentByCustomerId(
            context.CustomerId, since);

        if (recentTransactions.Count >= _options.VelocityThreshold)
        {
            triggeredRules.Add(
                $"Velocity: {recentTransactions.Count} transactions in last {_options.VelocityWindow.TotalMinutes} minutes (threshold: {_options.VelocityThreshold})");
        }

        // Geographic anomaly: compare customer country with most recent transaction's country
        var mostRecent = recentTransactions.FirstOrDefault();
        if (mostRecent is not null &&
            !string.IsNullOrEmpty(mostRecent.CustomerCountry) &&
            !string.Equals(mostRecent.CustomerCountry, context.CustomerCountry, StringComparison.OrdinalIgnoreCase))
        {
            triggeredRules.Add(
                $"GeoAnomaly: Country changed from '{mostRecent.CustomerCountry}' to '{context.CustomerCountry}'");
        }

        var isSuspicious = triggeredRules.Count > 0;
        var action = DetermineAction(triggeredRules);

        return new FraudCheckResult(isSuspicious, action, triggeredRules);
    }

    private static FraudAction DetermineAction(List<string> triggeredRules)
    {
        if (triggeredRules.Count == 0)
            return FraudAction.Allow;

        // Both velocity and geo anomaly triggered → Block
        var hasVelocity = triggeredRules.Any(r => r.StartsWith("Velocity:"));
        var hasGeoAnomaly = triggeredRules.Any(r => r.StartsWith("GeoAnomaly:"));

        if (hasVelocity && hasGeoAnomaly)
            return FraudAction.Block;

        // Velocity alone → Block (high risk)
        if (hasVelocity)
            return FraudAction.Block;

        // Geo anomaly alone → Review
        return FraudAction.Review;
    }
}