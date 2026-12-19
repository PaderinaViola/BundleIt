using EShopService.Billing.Application;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.ValueObjects;
using EShopService.Billing.Presentation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Billing.Presentation.Controllers;

[ApiController]
[Route("api/v1/payouts")]
public sealed class PayoutsController : IdempotentControllerBase
{
    private readonly IBillingService _billingService;

    public PayoutsController(IIdempotencyStore idempotencyStore, IBillingService billingService)
        : base(idempotencyStore) => _billingService = billingService;

    [HttpPost("disbursements", Name = "requestArtistPayout")]
    [ProducesResponseType(typeof(PayoutResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetailsDto), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RequestArtistPayout(
        [FromBody] RequestPayoutRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var amount = Money.Of(request.RequestedAmount.Amount, request.RequestedAmount.Currency);

        return ExecuteIdempotentAsync(
            request,
            idempotencyKey,
            StatusCodes.Status201Created,
            async token =>
            {
                var result = await _billingService.RequestArtistPayoutAsync(
                    request.ArtistId, amount, Guid.Parse(idempotencyKey!), token);
                return new PayoutResponseDto
                {
                    PayoutId = result.PayoutId,
                    ArtistId = result.ArtistId,
                    Amount = new MoneyDto { Amount = result.Amount, Currency = result.Currency },
                    Status = Enum.Parse<PayoutStatusDto>(result.Status),
                    RequestedAtUtc = result.RequestedAtUtc
                };
            },
            cancellationToken,
            response => $"/api/v1/payouts/{response.PayoutId:D}");
    }
}
