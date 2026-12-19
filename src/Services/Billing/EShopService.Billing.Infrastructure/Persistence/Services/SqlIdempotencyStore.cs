using System.Data;
using System.Security.Cryptography;
using System.Text;
using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Infrastructure.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EShopService.Billing.Infrastructure.Persistence.Services;

internal sealed class SqlIdempotencyStore : IIdempotencyStore
{
    private readonly BillingDbContext _dbContext;

    public SqlIdempotencyStore(BillingDbContext dbContext) => _dbContext = dbContext;

    public async Task<StoredIdempotentResponse> ExecuteAsync(
        Guid idempotencyKey,
        string requestPath,
        string requestPayloadHash,
        Func<CancellationToken, Task<StoredIdempotentResponse>> execute,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execute);

        await using var transaction = _dbContext.Database.IsRelational()
            ? await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var now = DateTimeOffset.UtcNow;
        IQueryable<IdempotentRequestRecord> existingQuery;
        if (_dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer")
        {
            existingQuery = _dbContext.IdempotentRequestRecords.FromSqlInterpolated(
                $"SELECT * FROM [billing].[IdempotentRequestRecords] WITH (UPDLOCK, HOLDLOCK, NOWAIT) WHERE [IdempotencyKey] = {idempotencyKey} AND [RequestPath] = {requestPath}");
        }
        else
        {
            existingQuery = _dbContext.IdempotentRequestRecords.Where(
                record => record.IdempotencyKey == idempotencyKey && record.RequestPath == requestPath);
        }

        IdempotentRequestRecord? existing;
        try
        {
            existing = await existingQuery.SingleOrDefaultAsync(cancellationToken);
        }
        catch (SqlException exception) when (exception.Number == 1222)
        {
            throw new IdempotencyRequestInProgressException();
        }

        if (existing is not null && existing.ExpiresAtUtc > now)
        {
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(existing.RequestPayloadHash),
                    Encoding.UTF8.GetBytes(requestPayloadHash)))
                throw new IdempotencyConflictException(idempotencyKey);

            return new StoredIdempotentResponse(
                existing.ResponseStatusCode,
                existing.ResponseBodyJson,
                IsReplay: true);
        }

        var response = await execute(cancellationToken);
        if (existing is null)
        {
            _dbContext.IdempotentRequestRecords.Add(new IdempotentRequestRecord
            {
                IdempotencyKey = idempotencyKey,
                RequestPath = requestPath,
                RequestPayloadHash = requestPayloadHash,
                ResponseStatusCode = response.StatusCode,
                ResponseBodyJson = response.ResponseBodyJson,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddHours(24)
            });
        }
        else
        {
            existing.RequestPayloadHash = requestPayloadHash;
            existing.ResponseStatusCode = response.StatusCode;
            existing.ResponseBodyJson = response.ResponseBodyJson;
            existing.CreatedAtUtc = now;
            existing.ExpiresAtUtc = now.AddHours(24);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return response with { IsReplay = false };
    }
}
