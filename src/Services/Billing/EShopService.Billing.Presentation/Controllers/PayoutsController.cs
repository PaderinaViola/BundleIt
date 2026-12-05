using Microsoft.AspNetCore.Mvc;
using EShopService.Billing.Application.CommandHandlers;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Presentation.Dtos;

namespace EShopService.Billing.Presentation.Controllers;

[ApiController]
[Route("api/v1/payouts")]
public sealed class PayoutsController : ControllerBase
{
    private readonly RequestPayoutCommandHandler _requestPayoutHandler;

    public PayoutsController(RequestPayoutCommandHandler requestPayoutHandler)
        => _requestPayoutHandler = requestPayoutHandler;

    [HttpPost("disbursements")]
    public async Task<ActionResult<PayoutResponse>> RequestPayout(
        [FromBody] RequestPayoutRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var amount = Money.Of(request.RequestedAmount.Amount, request.RequestedAmount.Currency);
        var result = await _requestPayoutHandler.HandleAsync(request.ArtistId, amount, idempotencyKey, cancellationToken);

        var response = new PayoutResponse(
            result.PayoutId,
            result.ArtistId,
            new MoneyDto(result.Amount, result.Currency),
            result.Status,
            result.RequestedAtUtc);

        return CreatedAtAction(nameof(RequestPayout), response);
    }
}
