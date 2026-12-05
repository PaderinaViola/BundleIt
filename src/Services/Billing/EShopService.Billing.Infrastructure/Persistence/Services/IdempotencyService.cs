using EShopService.Billing.Application.Ports;
using EShopService.Billing.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace EShopService.Billing.Infrastructure.Persistence.Services;

internal sealed class IdempotencyService : IIdempotencyService
{
    private readonly BillingDbContext _dbContext;

    public IdempotencyService(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(bool Exists, int? StatusCode, string? ResponseBody)> CheckIdempotencyAsync(
        Guid idempotencyKey, string endpoint, string payloadHash, CancellationToken ct = default)
    {
        var existingRequest = await _dbContext.IdempotentRequests
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey && r.Endpoint == endpoint, ct);

        if (existingRequest == null)
        {
            return (false, null, null);
        }

        // If payload hash matches, return cached response
        if (existingRequest.PayloadHash == payloadHash)
        {
            return (true, existingRequest.ResponseStatusCode, existingRequest.ResponseBodyJson);
        }

        // If payload hash doesn't match, it's a conflict (we'll let the middleware throw the exception)
        return (true, null, null);
    }

    public async Task RecordIdempotentRequestAsync(
        Guid idempotencyKey, string endpoint, string payloadHash, int statusCode, string responseBody, CancellationToken ct = default)
    {
        var idempotentRequest = new IdempotentRequest
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = idempotencyKey,
            Endpoint = endpoint,
            PayloadHash = payloadHash,
            ResponseStatusCode = statusCode,
            ResponseBodyJson = responseBody,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _dbContext.IdempotentRequests.Add(idempotentRequest);
        await _dbContext.SaveChangesAsync(ct);
    }
}
