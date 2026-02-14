using System.Globalization;
using System.Text.Json;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Domain.Events;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;

namespace PaymentOrchestration.Application.Orchestration;

public class OrchestrationService(
    ITransactionRepository transactionRepository,
    IIdempotencyRepository idempotencyRepository,
    IOutboxEventRepository outboxEventRepository,
    IMerchantRepository merchantRepository,
    IRefundRepository refundRepository,
    IRoutingEngine routingEngine,
    ICascadingPspExecutor cascadingExecutor,
    IReadOnlyDictionary<string, IPspConnector> pspConnectors,
    IAuditLogger auditLogger,
    IFraudDetectionService fraudDetectionService) : IOrchestrationService
{
    public async Task<ChargeResult> ProcessCharge(ChargeCommand command)
    {
        ValidateChargeCommand(command);

        var existingRecord = await idempotencyRepository.GetByKey(command.IdempotencyKey);
        if (existingRecord is not null && existingRecord.ExpiresAt > DateTime.UtcNow)
            return JsonSerializer.Deserialize<ChargeResult>(existingRecord.ResponseBody)!;

        var now = DateTime.UtcNow;
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            MerchantId = command.MerchantId,
            CustomerId = command.CustomerId,
            IdempotencyKey = command.IdempotencyKey,
            Amount = command.Amount,
            Currency = command.Currency,
            Status = TransactionStatus.Pending,
            PaymentMethodToken = command.PaymentMethodToken,
            CustomerCountry = command.CustomerCountry,
            CreatedAt = now,
            UpdatedAt = now
        };

        await transactionRepository.Create(transaction);

        await PublishOutboxEvent(transaction.Id, new PaymentInitiatedEvent(
            transaction.Id, transaction.Amount, transaction.Currency));

        var fraudContext = new FraudCheckContext(
            CustomerId: command.CustomerId,
            Amount: command.Amount,
            Currency: command.Currency,
            CustomerCountry: command.CustomerCountry,
            IpAddress: string.Empty,
            PaymentMethodToken: command.PaymentMethodToken);

        var fraudResult = await fraudDetectionService.Evaluate(fraudContext);

        if (fraudResult.RecommendedAction == FraudAction.Block)
        {
            transaction.Status = TransactionStatus.Failed;
            transaction.UpdatedAt = DateTime.UtcNow;
            await transactionRepository.Update(transaction);

            var reason = $"Blocked by fraud detection: {string.Join("; ", fraudResult.TriggeredRules)}";
            await PublishOutboxEvent(transaction.Id, new PaymentFailedEvent(transaction.Id, reason));

            var blockedResult = new ChargeResult(transaction.Id, TransactionStatus.Failed, null, null, reason);
            await SaveIdempotencyRecord(command.IdempotencyKey, blockedResult);
            return blockedResult;
        }

        var pspConfigs = await merchantRepository.GetMerchantPspConfigs(command.MerchantId);
        var routingRules = await merchantRepository.GetRoutingRules(command.MerchantId);
        var merchantConfig = new MerchantConfiguration(command.MerchantId, pspConfigs, routingRules);

        var routingContext = new RoutingContext(
            transaction, merchantConfig, command.Currency,
            command.Amount, command.CustomerCountry, command.PaymentMethodType);

        var routingResult = await routingEngine.Route(routingContext);

        if (!routingResult.Success)
        {
            transaction.Status = TransactionStatus.Failed;
            transaction.UpdatedAt = DateTime.UtcNow;
            await transactionRepository.Update(transaction);

            await PublishOutboxEvent(transaction.Id, new PaymentFailedEvent(
                transaction.Id, routingResult.FailureReason ?? "No eligible PSP available"));

            var failedResult = new ChargeResult(
                transaction.Id, TransactionStatus.Failed, null, null, routingResult.FailureReason);
            await SaveIdempotencyRecord(command.IdempotencyKey, failedResult);
            return failedResult;
        }

        var chargeRequest = new PspChargeRequest(
            MerchantPspCredentialId: command.MerchantId.ToString(),
            Amount: command.Amount,
            Currency: command.Currency,
            TokenizedCard: command.PaymentMethodToken,
            Metadata: new Dictionary<string, string>
            {
                ["transactionId"] = transaction.Id.ToString(),
                ["customerId"] = command.CustomerId.ToString()
            });

        var cascadeResult = await cascadingExecutor.ExecuteWithCascade(
            transaction.Id, routingResult, chargeRequest, pspConnectors);

        if (cascadeResult.Success)
        {
            transaction.Status = TransactionStatus.Succeeded;
            transaction.PspIdUsed = cascadeResult.ProcessedByPspId;
            transaction.PspTransactionId = cascadeResult.Response?.PspTransactionId;
        }
        else if (cascadeResult.IsDeclined)
        {
            transaction.Status = TransactionStatus.Declined;
        }
        else
        {
            transaction.Status = TransactionStatus.Failed;
        }

        transaction.UpdatedAt = DateTime.UtcNow;
        await transactionRepository.Update(transaction);

        if (cascadeResult.Success)
        {
            await PublishOutboxEvent(transaction.Id, new PaymentSucceededEvent(
                transaction.Id, cascadeResult.ProcessedByPspId!, cascadeResult.Response!.PspTransactionId!));
        }
        else
        {
            var reason = cascadeResult.IsDeclined
                ? $"Declined: {cascadeResult.Response?.Code}"
                : cascadeResult.Response?.ErrorMessage ?? "All PSP attempts failed";
            await PublishOutboxEvent(transaction.Id, new PaymentFailedEvent(transaction.Id, reason));
        }

        await auditLogger.Log(new AuditEntry(
            Actor: command.MerchantId.ToString(),
            Action: "ProcessCharge",
            ResourceType: "Transaction",
            ResourceId: transaction.Id.ToString(),
            Timestamp: DateTime.UtcNow,
            Metadata: new Dictionary<string, string>
            {
                ["status"] = transaction.Status.ToString(),
                ["amount"] = command.Amount.ToString(CultureInfo.InvariantCulture),
                ["currency"] = command.Currency
            }));

        var result = new ChargeResult(
            transaction.Id, transaction.Status, transaction.PspIdUsed,
            transaction.PspTransactionId,
            cascadeResult.Success ? null : cascadeResult.Response?.ErrorMessage);

        await SaveIdempotencyRecord(command.IdempotencyKey, result);
        return result;
    }

    public async Task<RefundResult> ProcessRefund(RefundCommand command)
    {
        var transaction = await transactionRepository.GetById(command.TransactionId);
        if (transaction is null)
            throw new KeyNotFoundException($"Transaction {command.TransactionId} not found");

        if (transaction.Status != TransactionStatus.Succeeded)
            throw new InvalidOperationException(
                $"Transaction {command.TransactionId} is in {transaction.Status} status and cannot be refunded. Only succeeded transactions can be refunded.");

        var refund = new Refund
        {
            Id = Guid.NewGuid(),
            OriginalTransactionId = transaction.Id,
            Amount = command.Amount,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };

        await refundRepository.Create(refund);

        if (string.IsNullOrEmpty(transaction.PspIdUsed) ||
            !pspConnectors.TryGetValue(transaction.PspIdUsed, out var connector))
        {
            refund.Status = "Failed";
            await refundRepository.Update(refund);
            return new RefundResult(refund.Id, TransactionStatus.Failed,
                $"PSP connector '{transaction.PspIdUsed}' not available");
        }

        var refundRequest = new PspRefundRequest(
            MerchantPspCredentialId: transaction.MerchantId.ToString(),
            PspTransactionId: transaction.PspTransactionId!,
            Amount: command.Amount,
            Currency: transaction.Currency,
            Metadata: new Dictionary<string, string>
            {
                ["transactionId"] = transaction.Id.ToString(),
                ["refundId"] = refund.Id.ToString()
            });

        var pspResponse = await connector.Refund(refundRequest);

        if (pspResponse.Success)
        {
            refund.Status = "Succeeded";
            refund.PspRefundId = pspResponse.PspRefundId;
            await refundRepository.Update(refund);

            transaction.Status = TransactionStatus.Refunded;
            transaction.UpdatedAt = DateTime.UtcNow;
            await transactionRepository.Update(transaction);

            await PublishOutboxEvent(transaction.Id, new PaymentRefundedEvent(
                transaction.Id, refund.Id, command.Amount));
        }
        else
        {
            refund.Status = "Failed";
            await refundRepository.Update(refund);
        }

        await auditLogger.Log(new AuditEntry(
            Actor: transaction.MerchantId.ToString(),
            Action: "ProcessRefund",
            ResourceType: "Refund",
            ResourceId: refund.Id.ToString(),
            Timestamp: DateTime.UtcNow,
            Metadata: new Dictionary<string, string>
            {
                ["transactionId"] = transaction.Id.ToString(),
                ["status"] = refund.Status,
                ["amount"] = command.Amount.ToString(CultureInfo.InvariantCulture)
            }));

        return new RefundResult(
            refund.Id,
            pspResponse.Success ? TransactionStatus.Refunded : TransactionStatus.Failed,
            pspResponse.Success ? null : pspResponse.ErrorMessage);
    }

    public async Task<TransactionStatus> GetTransactionStatus(Guid transactionId)
    {
        var transaction = await transactionRepository.GetById(transactionId);
        if (transaction is null)
            throw new KeyNotFoundException($"Transaction {transactionId} not found");

        return transaction.Status;
    }

    private static void ValidateChargeCommand(ChargeCommand command)
    {
        if (command.MerchantId == Guid.Empty)
            throw new ArgumentException("MerchantId is required", nameof(command));
        if (command.CustomerId == Guid.Empty)
            throw new ArgumentException("CustomerId is required", nameof(command));
        if (string.IsNullOrWhiteSpace(command.IdempotencyKey))
            throw new ArgumentException("IdempotencyKey is required", nameof(command));
        if (command.Amount <= 0)
            throw new ArgumentException("Amount must be greater than zero", nameof(command));
        if (string.IsNullOrWhiteSpace(command.Currency))
            throw new ArgumentException("Currency is required", nameof(command));
        if (string.IsNullOrWhiteSpace(command.PaymentMethodToken))
            throw new ArgumentException("PaymentMethodToken is required", nameof(command));
    }

    private async Task PublishOutboxEvent(Guid transactionId, DomainEvent domainEvent)
    {
        var outboxEvent = new OutboxEvent
        {
            Id = Guid.NewGuid(),
            TransactionId = transactionId,
            EventType = domainEvent.EventType,
            Payload = JsonSerializer.Serialize<object>(domainEvent),
            IsPublished = false,
            CreatedAt = DateTime.UtcNow
        };

        await outboxEventRepository.Create(outboxEvent);
    }

    private async Task SaveIdempotencyRecord(string idempotencyKey, ChargeResult result)
    {
        var record = new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = idempotencyKey,
            ResponseBody = JsonSerializer.Serialize(result),
            StatusCode = 200,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24)
        };

        await idempotencyRepository.Create(record);
    }
}