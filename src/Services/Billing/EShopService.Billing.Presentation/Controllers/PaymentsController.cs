using EShopService.Billing.Application;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Presentation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Billing.Presentation.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : IdempotentControllerBase
{
    private readonly IBillingService _billingService;

    public PaymentsController(IIdempotencyStore idempotencyStore, IBillingService billingService)
        : base(idempotencyStore) => _billingService = billingService;

    [HttpPost("authorizations", Name = "authorizePayment")]
    [ProducesResponseType(typeof(PaymentAuthorizationResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> AuthorizePayment(
        [FromBody] AuthorizePaymentRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var totalAmount = Money.Of(request.TotalAmount.Amount, request.TotalAmount.Currency);
        var purchaseIds = request.Allocations.Select(allocation => allocation.PurchaseId).ToArray();

        return ExecuteIdempotentAsync(
            request,
            idempotencyKey,
            StatusCodes.Status200OK,
            async token =>
            {
                var result = await _billingService.AuthorizePaymentAsync(
                    request.BuyerId, totalAmount, purchaseIds, Guid.Parse(idempotencyKey!), token);
                return new PaymentAuthorizationResponseDto
                {
                    PaymentId = result.PaymentId,
                    Authorized = result.Authorized,
                    Status = Enum.Parse<PaymentStatusDto>(result.Status),
                    ProviderReference = result.ProviderReference,
                    FailureReasonCode = result.FailureReasonCode,
                    ProcessedAtUtc = result.ProcessedAtUtc
                };
            },
            cancellationToken);
    }

    [HttpGet("{paymentId:guid}", Name = "getPaymentById")]
    [ProducesResponseType(typeof(PaymentDetailsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PaymentDetailsResponseDto>> GetPaymentById(
        [FromRoute] Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var result = await _billingService.GetPaymentByIdAsync(paymentId, cancellationToken);
        if (result is null)
            throw new PaymentNotFoundException(paymentId);

        return Ok(new PaymentDetailsResponseDto
        {
            PaymentId = result.PaymentId,
            BuyerId = result.BuyerId,
            TotalAmount = new MoneyDto { Amount = result.Amount, Currency = result.Currency },
            Status = Enum.Parse<PaymentStatusDto>(result.Status),
            InvoiceId = result.InvoiceId,
            CreatedAtUtc = result.CreatedAtUtc
        });
    }

    [HttpPost("{paymentId:guid}/refunds", Name = "issuePaymentRefund")]
    [ProducesResponseType(typeof(RefundResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> IssuePaymentRefund(
        [FromRoute] Guid paymentId,
        [FromBody] RefundPaymentRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var refundAmount = Money.Of(request.RefundAmount.Amount, request.RefundAmount.Currency);

        return ExecuteIdempotentAsync(
            request,
            idempotencyKey,
            StatusCodes.Status200OK,
            async token =>
            {
                var result = await _billingService.IssuePaymentRefundAsync(
                    paymentId,
                    request.PurchaseId,
                    refundAmount,
                    request.Reason,
                    Guid.Parse(idempotencyKey!),
                    token);
                return new RefundResponseDto
                {
                    RefundId = result.RefundId,
                    PaymentId = result.PaymentId,
                    PurchaseId = result.PurchaseId,
                    RefundedAmount = new MoneyDto { Amount = result.Amount, Currency = result.Currency },
                    Status = Enum.Parse<RefundStatusDto>(result.Status),
                    RefundedAtUtc = result.RefundedAtUtc
                };
            },
            cancellationToken);
    }
}
