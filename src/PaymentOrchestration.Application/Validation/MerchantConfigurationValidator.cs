using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Validation;

public class MerchantConfigurationValidator
{
    public ValidationResult Validate(
        IEnumerable<MerchantPspConfig> pspConfigs,
        IEnumerable<RoutingRule> routingRules)
    {
        var result = new ValidationResult();

        foreach (var config in pspConfigs)
            ValidatePspConfig(config, result);

        foreach (var rule in routingRules)
            ValidateRoutingRule(rule, result);

        return result;
    }

    private static void ValidatePspConfig(MerchantPspConfig config, ValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(config.PspId))
            result.AddError($"PSP config '{config.Id}': PspId must not be empty.");

        if (string.IsNullOrWhiteSpace(config.EncryptedCredentials))
            result.AddError($"PSP config '{config.Id}': EncryptedCredentials must not be empty.");

        if (config.FeePercentage < 0)
            result.AddError($"PSP config '{config.Id}': FeePercentage must be >= 0.");

        if (config.FeeFixed < 0)
            result.AddError($"PSP config '{config.Id}': FeeFixed must be >= 0.");
    }

    private static void ValidateRoutingRule(RoutingRule rule, ValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(rule.TargetPspId))
            result.AddError($"Routing rule '{rule.Id}': TargetPspId must not be empty.");

        if (rule.Priority <= 0)
            result.AddError($"Routing rule '{rule.Id}': Priority must be > 0.");

        if (rule.MinAmount.HasValue && rule.MaxAmount.HasValue && rule.MinAmount > rule.MaxAmount)
            result.AddError($"Routing rule '{rule.Id}': MinAmount must be <= MaxAmount.");
    }
}
