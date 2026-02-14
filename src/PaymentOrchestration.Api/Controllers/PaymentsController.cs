using Microsoft.AspNetCore.Mvc;
using PaymentOrchestration.Api.DTOs;
using PaymentOrchestration.Application.Orchestration;

namespace PaymentOrchestration.Api.Controllers;

[ApiController]
[Route("v1/payments")]
public class PaymentsController(
    IOrchestrationService orchestrationService
) : ControllerBase
{
    [HttpPost("charge")]
    public async Task<ActionResult<ChargeResponse>> Charge([FromBody] ChargeRequest request)
    {
        try
        {
            var command = new ChargeCommand(
                request.MerchantId,
                request.CustomerId,
                request.IdempotencyKey,
                request.Amount,
                request.Currency,
                request.PaymentMethodToken,
                request.CustomerCountry,
                request.PaymentMethodType);

            var result = await orchestrationService.ProcessCharge(command);

            return Ok(new ChargeResponse(
                result.TransactionId,
                result.Status.ToString(),
                result.PspIdUsed,
                result.PspTransactionId,
                result.ErrorMessage));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{transactionId}/status")]
    public async Task<ActionResult<TransactionStatusResponse>> GetStatus(Guid transactionId)
    {
        try
        {
            var status = await orchestrationService.GetTransactionStatus(transactionId);

            return Ok(new TransactionStatusResponse(transactionId, status.ToString()));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("{transactionId}/refund")]
    public async Task<ActionResult<RefundResponse>> Refund(Guid transactionId, [FromBody] RefundRequest request)
    {
        try
        {
            var command = new RefundCommand(transactionId, request.Amount);
            var result = await orchestrationService.ProcessRefund(command);

            return Ok(new RefundResponse(
                result.RefundId,
                result.Status.ToString(),
                result.ErrorMessage));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}