using Microsoft.AspNetCore.Mvc;
using EShopService.Billing.Application.CommandHandlers;
using EShopService.Billing.Application.QueryHandlers;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Presentation.Dtos;

namespace EShopService.Billing.Presentation.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly AuthorizePaymentCommandHandler _authorizePaymentHandler;
    private readonly GetPaymentByIdQueryHandler _getPaymentHandler;
    private readonly IssueRefundCommandHandler _issueRefundHandler;

    public PaymentsController(
        AuthorizePaymentCommandHandler authorizePaymentHandler,
        GetPaymentByIdQueryHandler getPaymentHandler,
        IssueRefundCommandHandler issueRefundHandler)
    {
        _authorizePaymentHandler = authorizePaymentHandler;
        _getPaymentHandler = getPaymentHandler;
        _issueRefundHandler = issueRefundHandler;
    }

    [HttpPost("authorizations")]
    public async Task<ActionResult<PaymentAuthorizationResponse>> AuthorizePayment(
        [FromBody] AuthorizePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var totalMoney = Money.Of(request.TotalAmount.Amount, request.TotalAmount.Currency);
        var purchaseIds = request.Allocations.Select(a => a.PurchaseId).ToArray();

        var result = await _authorizePaymentHandler.HandleAsync(
            request.BuyerId, totalMoney, purchaseIds, idempotencyKey, cancellationToken);

        var response = new PaymentAuthorizationResponse(
            result.PaymentId,
            result.Authorized,
            result.Status,
            result.ProviderReference,
            result.FailureReasonCode,
            result.ProcessedAtUtc);

        return Ok(response);
    }

    [HttpGet("{paymentId}")]
    public async Task<ActionResult<PaymentDetailsResponse>> GetPayment(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var result = await _getPaymentHandler.HandleAsync(paymentId, cancellationToken);
        if (result == null)
            return NotFound();

        var response = new PaymentDetailsResponse(
            result.PaymentId,
            result.BuyerId,
            new MoneyDto(result.Amount, result.Currency),
            result.Status,
            result.InvoiceId,
            result.CreatedAtUtc);

        return Ok(response);
    }

    [HttpPost("{paymentId}/refunds")]
    public async Task<ActionResult<RefundResponse>> IssueRefund(
        Guid paymentId,
        [FromBody] RefundPaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var refundMoney = Money.Of(request.RefundAmount.Amount, request.RefundAmount.Currency);

        var result = await _issueRefundHandler.HandleAsync(
            paymentId, request.PurchaseId, refundMoney, request.Reason, idempotencyKey, cancellationToken);

        var response = new RefundResponse(
            result.RefundId,
            result.PaymentId,
            result.PurchaseId,
            new MoneyDto(result.Amount, result.Currency),
            result.Status,
            result.RefundedAtUtc);

        return Ok(response);
    }
}
