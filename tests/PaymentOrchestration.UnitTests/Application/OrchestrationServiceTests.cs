using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using PaymentOrchestration.Application.Orchestration;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;
using PaymentOrchestration.Domain.Repositories;
using PaymentOrchestration.Domain.Services;

namespace PaymentOrchestration.UnitTests.Application;

public class OrchestrationServiceTests
{
    private readonly ITransactionRepository _transactionRepo;
    private readonly IIdempotencyRepository _idempotencyRepo;
    private readonly IOutboxEventRepository _outboxEventRepo;
    private readonly IMerchantRepository _merchantRepo;
    private readonly IRefundRepository _refundRepo;
    private readonly IRoutingEngine _routingEngine;
    private readonly ICascadingPspExecutor _cascadingExecutor;
    private readonly IAuditLogger _auditLogger;
    private readonly IFraudDetectionService _fraudDetectionService;
    private readonly IPspConnector _stubConnector;
    private readonly IReadOnlyDictionary<string, IPspConnector> _connectors;
    private readonly OrchestrationService _sut;

    public OrchestrationServiceTests()
    {
        _transactionRepo = Substitute.For<ITransactionRepository>();
        _idempotencyRepo = Substitute.For<IIdempotencyRepository>();
        _outboxEventRepo = Substitute.For<IOutboxEventRepository>();
        _merchantRepo = Substitute.For<IMerchantRepository>();
        _refundRepo = Substitute.For<IRefundRepository>();
        _routingEngine = Substitute.For<IRoutingEngine>();
        _cascadingExecutor = Substitute.For<ICascadingPspExecutor>();
        _auditLogger = Substitute.For<IAuditLogger>();
        _fraudDetectionService = Substitute.For<IFraudDetectionService>();

        // Default: fraud check allows all transactions
        _fraudDetectionService.Evaluate(Arg.Any<FraudCheckContext>())
            .Returns(new FraudCheckResult(false, FraudAction.Allow, new List<string>()));

        _stubConnector = Substitute.For<IPspConnector>();
        _stubConnector.PspId.Returns("psp-a");
        _connectors = new Dictionary<string, IPspConnector> { ["psp-a"] = _stubConnector };

        _transactionRepo.Create(Arg.Any<Transaction>())
            .Returns(ci => ci.Arg<Transaction>());
        _transactionRepo.Update(Arg.Any<Transaction>())
            .Returns(ci => ci.Arg<Transaction>());
        _outboxEventRepo.Create(Arg.Any<OutboxEvent>())
            .Returns(ci => ci.Arg<OutboxEvent>());
        _idempotencyRepo.Create(Arg.Any<IdempotencyRecord>())
            .Returns(ci => ci.Arg<IdempotencyRecord>());
        _refundRepo.Create(Arg.Any<Refund>())
            .Returns(ci => ci.Arg<Refund>());
        _refundRepo.Update(Arg.Any<Refund>())
            .Returns(ci => ci.Arg<Refund>());

        _sut = new OrchestrationService(
            _transactionRepo, _idempotencyRepo, _outboxEventRepo,
            _merchantRepo, _refundRepo, _routingEngine, _cascadingExecutor,
            _connectors, _auditLogger, _fraudDetectionService);
    }

    private static ChargeCommand CreateValidCommand(string? idempotencyKey = null) => new(
        MerchantId: Guid.NewGuid(),
        CustomerId: Guid.NewGuid(),
        IdempotencyKey: idempotencyKey ?? Guid.NewGuid().ToString(),
        Amount: 100.00m,
        Currency: "USD",
        PaymentMethodToken: "tok_test_123",
        CustomerCountry: "US",
        PaymentMethodType: "card");

    private void SetupSuccessfulRouting()
    {
        _merchantRepo.GetMerchantPspConfigs(Arg.Any<Guid>())
            .Returns(new List<MerchantPspConfig>());
        _merchantRepo.GetRoutingRules(Arg.Any<Guid>())
            .Returns(new List<RoutingRule>());

        _routingEngine.Route(Arg.Any<RoutingContext>())
            .Returns(new RoutingResult(
                Success: true,
                RankedCandidates: new[]
                {
                    new PspCandidate("psp-a", 0.95m, 0.30m, 0.98, TimeSpan.FromMilliseconds(200))
                },
                FailureReason: null));
    }

    private void SetupSuccessfulCascade()
    {
        _cascadingExecutor.ExecuteWithCascade(
                Arg.Any<Guid>(), Arg.Any<RoutingResult>(),
                Arg.Any<PspChargeRequest>(), Arg.Any<IReadOnlyDictionary<string, IPspConnector>>())
            .Returns(new CascadeResult(
                Success: true,
                IsDeclined: false,
                Response: new PspChargeResponse(true, "psp-txn-123", PspResponseCode.Approved, null),
                ProcessedByPspId: "psp-a",
                Attempts: new List<TransactionAttempt>()));
    }

    // --- Validation Tests ---

    [Fact]
    public async Task ProcessCharge_EmptyMerchantId_ThrowsArgumentException()
    {
        var command = CreateValidCommand() with { MerchantId = Guid.Empty };
        var act = () => _sut.ProcessCharge(command);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*MerchantId*");
    }

    [Fact]
    public async Task ProcessCharge_EmptyIdempotencyKey_ThrowsArgumentException()
    {
        var command = CreateValidCommand() with { IdempotencyKey = "" };
        var act = () => _sut.ProcessCharge(command);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*IdempotencyKey*");
    }

    [Fact]
    public async Task ProcessCharge_ZeroAmount_ThrowsArgumentException()
    {
        var command = CreateValidCommand() with { Amount = 0 };
        var act = () => _sut.ProcessCharge(command);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Amount*");
    }

    [Fact]
    public async Task ProcessCharge_NegativeAmount_ThrowsArgumentException()
    {
        var command = CreateValidCommand() with { Amount = -10m };
        var act = () => _sut.ProcessCharge(command);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Amount*");
    }

    // --- Idempotency Tests ---

    [Fact]
    public async Task ProcessCharge_DuplicateIdempotencyKey_ReturnsCachedResult()
    {
        var cachedResult = new ChargeResult(
            Guid.NewGuid(), TransactionStatus.Succeeded, "psp-a", "psp-txn-1", null);

        _idempotencyRepo.GetByKey("key-123")
            .Returns(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = "key-123",
                ResponseBody = JsonSerializer.Serialize(cachedResult),
                StatusCode = 200,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(23)
            });

        var command = CreateValidCommand("key-123");
        var result = await _sut.ProcessCharge(command);

        result.TransactionId.Should().Be(cachedResult.TransactionId);
        result.Status.Should().Be(TransactionStatus.Succeeded);
        await _transactionRepo.DidNotReceive().Create(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task ProcessCharge_ExpiredIdempotencyKey_ProcessesNewTransaction()
    {
        _idempotencyRepo.GetByKey("key-expired")
            .Returns(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = "key-expired",
                ResponseBody = "{}",
                StatusCode = 200,
                CreatedAt = DateTime.UtcNow.AddHours(-25),
                ExpiresAt = DateTime.UtcNow.AddHours(-1)
            });

        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand("key-expired");
        var result = await _sut.ProcessCharge(command);

        await _transactionRepo.Received(1).Create(Arg.Any<Transaction>());
        result.Status.Should().Be(TransactionStatus.Succeeded);
    }

    // --- Successful Charge Flow ---

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_ReturnsSucceededResult()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand();
        var result = await _sut.ProcessCharge(command);

        result.Status.Should().Be(TransactionStatus.Succeeded);
        result.PspIdUsed.Should().Be("psp-a");
        result.PspTransactionId.Should().Be("psp-txn-123");
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_PersistsPendingTransaction()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        TransactionStatus? capturedStatus = null;
        decimal? capturedAmount = null;
        string? capturedCurrency = null;
        Guid? capturedMerchantId = null;
        Guid? capturedCustomerId = null;
        string? capturedIdempotencyKey = null;

        _transactionRepo.Create(Arg.Do<Transaction>(t =>
        {
            capturedStatus = t.Status;
            capturedAmount = t.Amount;
            capturedCurrency = t.Currency;
            capturedMerchantId = t.MerchantId;
            capturedCustomerId = t.CustomerId;
            capturedIdempotencyKey = t.IdempotencyKey;
        })).Returns(ci => ci.Arg<Transaction>());

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        capturedStatus.Should().Be(TransactionStatus.Pending);
        capturedAmount.Should().Be(command.Amount);
        capturedCurrency.Should().Be(command.Currency);
        capturedMerchantId.Should().Be(command.MerchantId);
        capturedCustomerId.Should().Be(command.CustomerId);
        capturedIdempotencyKey.Should().Be(command.IdempotencyKey);
    }

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_UpdatesTransactionToSucceeded()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        await _transactionRepo.Received(1).Update(Arg.Is<Transaction>(t =>
            t.Status == TransactionStatus.Succeeded &&
            t.PspIdUsed == "psp-a" &&
            t.PspTransactionId == "psp-txn-123"));
    }

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_PublishesInitiatedAndSucceededEvents()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        await _outboxEventRepo.Received(2).Create(Arg.Any<OutboxEvent>());
        await _outboxEventRepo.Received(1).Create(Arg.Is<OutboxEvent>(e =>
            e.EventType == "payment.initiated"));
        await _outboxEventRepo.Received(1).Create(Arg.Is<OutboxEvent>(e =>
            e.EventType == "payment.succeeded"));
    }

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_SavesIdempotencyRecord()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        await _idempotencyRepo.Received(1).Create(Arg.Is<IdempotencyRecord>(r =>
            r.IdempotencyKey == command.IdempotencyKey));
    }

    [Fact]
    public async Task ProcessCharge_SuccessfulFlow_WritesAuditLog()
    {
        SetupSuccessfulRouting();
        SetupSuccessfulCascade();

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        await _auditLogger.Received(1).Log(Arg.Is<AuditEntry>(e =>
            e.Action == "ProcessCharge" &&
            e.ResourceType == "Transaction" &&
            e.Actor == command.MerchantId.ToString()));
    }

    // --- Routing Failure ---

    [Fact]
    public async Task ProcessCharge_RoutingFails_ReturnsFailedResult()
    {
        _merchantRepo.GetMerchantPspConfigs(Arg.Any<Guid>())
            .Returns(new List<MerchantPspConfig>());
        _merchantRepo.GetRoutingRules(Arg.Any<Guid>())
            .Returns(new List<RoutingRule>());

        _routingEngine.Route(Arg.Any<RoutingContext>())
            .Returns(new RoutingResult(false, Array.Empty<PspCandidate>(), "No eligible PSP"));

        var command = CreateValidCommand();
        var result = await _sut.ProcessCharge(command);

        result.Status.Should().Be(TransactionStatus.Failed);
        result.ErrorMessage.Should().Be("No eligible PSP");
    }

    [Fact]
    public async Task ProcessCharge_RoutingFails_PublishesFailedEvent()
    {
        _merchantRepo.GetMerchantPspConfigs(Arg.Any<Guid>())
            .Returns(new List<MerchantPspConfig>());
        _merchantRepo.GetRoutingRules(Arg.Any<Guid>())
            .Returns(new List<RoutingRule>());

        _routingEngine.Route(Arg.Any<RoutingContext>())
            .Returns(new RoutingResult(false, Array.Empty<PspCandidate>(), "No eligible PSP"));

        var command = CreateValidCommand();
        await _sut.ProcessCharge(command);

        await _outboxEventRepo.Received(1).Create(Arg.Is<OutboxEvent>(e =>
            e.EventType == "payment.initiated"));
        await _outboxEventRepo.Received(1).Create(Arg.Is<OutboxEvent>(e =>
            e.EventType == "payment.failed"));
    }

    // --- Declined Transaction ---

    [Fact]
    public async Task ProcessCharge_PspDeclines_ReturnsDeclinedResult()
    {
        SetupSuccessfulRouting();

        _cascadingExecutor.ExecuteWithCascade(
                Arg.Any<Guid>(), Arg.Any<RoutingResult>(),
                Arg.Any<PspChargeRequest>(), Arg.Any<IReadOnlyDictionary<string, IPspConnector>>())
            .Returns(new CascadeResult(
                Success: false,
                IsDeclined: true,
                Response: new PspChargeResponse(false, null, PspResponseCode.Declined_InsufficientFunds, "Insufficient funds"),
                ProcessedByPspId: null,
                Attempts: new List<TransactionAttempt>()));

        var command = CreateValidCommand();
        var result = await _sut.ProcessCharge(command);

        result.Status.Should().Be(TransactionStatus.Declined);
        result.PspIdUsed.Should().BeNull();
    }

    // --- All PSPs Fail (Transient) ---

    [Fact]
    public async Task ProcessCharge_AllPspsFail_ReturnsFailedResult()
    {
        SetupSuccessfulRouting();

        _cascadingExecutor.ExecuteWithCascade(
                Arg.Any<Guid>(), Arg.Any<RoutingResult>(),
                Arg.Any<PspChargeRequest>(), Arg.Any<IReadOnlyDictionary<string, IPspConnector>>())
            .Returns(new CascadeResult(
                Success: false,
                IsDeclined: false,
                Response: new PspChargeResponse(false, null, PspResponseCode.Error_Timeout, "Timeout"),
                ProcessedByPspId: null,
                Attempts: new List<TransactionAttempt>()));

        var command = CreateValidCommand();
        var result = await _sut.ProcessCharge(command);

        result.Status.Should().Be(TransactionStatus.Failed);
    }

    // --- GetTransactionStatus ---

    [Fact]
    public async Task GetTransactionStatus_ExistingTransaction_ReturnsStatus()
    {
        var txnId = Guid.NewGuid();
        _transactionRepo.GetById(txnId).Returns(new Transaction
        {
            Id = txnId,
            Status = TransactionStatus.Succeeded
        });

        var status = await _sut.GetTransactionStatus(txnId);
        status.Should().Be(TransactionStatus.Succeeded);
    }

    [Fact]
    public async Task GetTransactionStatus_NonExistentTransaction_ThrowsKeyNotFoundException()
    {
        _transactionRepo.GetById(Arg.Any<Guid>()).Returns((Transaction?)null);

        var act = () => _sut.GetTransactionStatus(Guid.NewGuid());
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    // --- ProcessRefund Tests ---

    private Transaction CreateSucceededTransaction() => new()
    {
        Id = Guid.NewGuid(),
        MerchantId = Guid.NewGuid(),
        CustomerId = Guid.NewGuid(),
        IdempotencyKey = Guid.NewGuid().ToString(),
        Amount = 100.00m,
        Currency = "USD",
        Status = TransactionStatus.Succeeded,
        PaymentMethodToken = "tok_test",
        CustomerCountry = "US",
        PspIdUsed = "psp-a",
        PspTransactionId = "psp-txn-123",
        CreatedAt = DateTime.UtcNow.AddMinutes(-10),
        UpdatedAt = DateTime.UtcNow.AddMinutes(-5)
    };

    [Fact]
    public async Task ProcessRefund_TransactionNotFound_ThrowsKeyNotFoundException()
    {
        _transactionRepo.GetById(Arg.Any<Guid>()).Returns((Transaction?)null);

        var command = new RefundCommand(Guid.NewGuid(), 50.00m);
        var act = () => _sut.ProcessRefund(command);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ProcessRefund_TransactionNotSucceeded_ThrowsInvalidOperationException()
    {
        var txn = CreateSucceededTransaction();
        txn.Status = TransactionStatus.Pending;
        _transactionRepo.GetById(txn.Id).Returns(txn);

        var command = new RefundCommand(txn.Id, 50.00m);
        var act = () => _sut.ProcessRefund(command);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*cannot be refunded*");
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_ReturnsRefundedResult()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 50.00m);
        var result = await _sut.ProcessRefund(command);

        result.Status.Should().Be(TransactionStatus.Refunded);
        result.RefundId.Should().NotBeEmpty();
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_CreatesRefundRecord()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        Guid capturedOriginalTxnId = Guid.Empty;
        decimal capturedAmount = 0;
        string capturedStatus = string.Empty;

        _refundRepo.Create(Arg.Do<Refund>(r =>
        {
            capturedOriginalTxnId = r.OriginalTransactionId;
            capturedAmount = r.Amount;
            capturedStatus = r.Status;
        })).Returns(ci => ci.Arg<Refund>());

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        capturedOriginalTxnId.Should().Be(txn.Id);
        capturedAmount.Should().Be(50.00m);
        capturedStatus.Should().Be("Pending");
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_UpdatesRefundStatusToSucceeded()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _refundRepo.Received(1).Update(Arg.Is<Refund>(r =>
            r.Status == "Succeeded" &&
            r.PspRefundId == "psp-refund-001"));
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_UpdatesTransactionToRefunded()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _transactionRepo.Received(1).Update(Arg.Is<Transaction>(t =>
            t.Id == txn.Id &&
            t.Status == TransactionStatus.Refunded));
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_PublishesRefundedEvent()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _outboxEventRepo.Received(1).Create(Arg.Is<OutboxEvent>(e =>
            e.EventType == "payment.refunded"));
    }

    [Fact]
    public async Task ProcessRefund_SuccessfulRefund_WritesAuditLog()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _auditLogger.Received(1).Log(Arg.Is<AuditEntry>(e =>
            e.Action == "ProcessRefund" &&
            e.ResourceType == "Refund"));
    }

    [Fact]
    public async Task ProcessRefund_PspRefundFails_ReturnsFailedResult()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(false, null, PspResponseCode.Error_ServerError, "PSP error"));

        var command = new RefundCommand(txn.Id, 50.00m);
        var result = await _sut.ProcessRefund(command);

        result.Status.Should().Be(TransactionStatus.Failed);
        result.ErrorMessage.Should().Be("PSP error");
    }

    [Fact]
    public async Task ProcessRefund_PspRefundFails_DoesNotUpdateTransactionStatus()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(false, null, PspResponseCode.Error_ServerError, "PSP error"));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        // Transaction should NOT be updated to Refunded on failure
        await _transactionRepo.DidNotReceive().Update(Arg.Any<Transaction>());
    }

    [Fact]
    public async Task ProcessRefund_PspRefundFails_DoesNotPublishRefundedEvent()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(false, null, PspResponseCode.Error_ServerError, "PSP error"));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _outboxEventRepo.DidNotReceive().Create(Arg.Any<OutboxEvent>());
    }

    [Fact]
    public async Task ProcessRefund_PspRefundFails_UpdatesRefundStatusToFailed()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(false, null, PspResponseCode.Error_ServerError, "PSP error"));

        var command = new RefundCommand(txn.Id, 50.00m);
        await _sut.ProcessRefund(command);

        await _refundRepo.Received(1).Update(Arg.Is<Refund>(r =>
            r.Status == "Failed"));
    }

    [Fact]
    public async Task ProcessRefund_CallsPspConnectorWithCorrectRequest()
    {
        var txn = CreateSucceededTransaction();
        _transactionRepo.GetById(txn.Id).Returns(txn);

        _stubConnector.Refund(Arg.Any<PspRefundRequest>())
            .Returns(new PspRefundResponse(true, "psp-refund-001", PspResponseCode.Approved, null));

        var command = new RefundCommand(txn.Id, 75.00m);
        await _sut.ProcessRefund(command);

        await _stubConnector.Received(1).Refund(Arg.Is<PspRefundRequest>(r =>
            r.PspTransactionId == txn.PspTransactionId &&
            r.Amount == 75.00m &&
            r.Currency == txn.Currency));
    }
}
