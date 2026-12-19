using EShopService.Billing.Application.Ports;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Infrastructure.Persistence;
using EShopService.Billing.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;

namespace EShopService.Billing.Infrastructure.Tests.Persistence;

public sealed class SqlIdempotencyStoreTests
{
    [Fact]
    public async Task ExecuteAsync_WhenRequestIsNew_StoresResponseAndExecutesOnce()
    {
        await using var context = CreateContext();
        var store = new SqlIdempotencyStore(context);
        var key = Guid.NewGuid();
        var response = new StoredIdempotentResponse(200, "{\"ok\":true}", IsReplay: false);
        var executions = 0;

        var firstResponse = await store.ExecuteAsync(
            key,
            "/api/v1/payments/authorizations",
            new string('a', 64),
            _ =>
            {
                executions++;
                return Task.FromResult(response);
            });
        var replay = await store.ExecuteAsync(
            key,
            "/api/v1/payments/authorizations",
            new string('a', 64),
            _ =>
            {
                executions++;
                return Task.FromResult(response);
            });

        Assert.False(firstResponse.IsReplay);
        Assert.True(replay.IsReplay);
        Assert.Equal(response.StatusCode, replay.StatusCode);
        Assert.Equal(response.ResponseBodyJson, replay.ResponseBodyJson);
        Assert.Equal(1, executions);
    }

    [Fact]
    public async Task ExecuteAsync_WhenPayloadDiffers_ThrowsContractConflictWithoutExecuting()
    {
        await using var context = CreateContext();
        var store = new SqlIdempotencyStore(context);
        var key = Guid.NewGuid();
        var executions = 0;

        await store.ExecuteAsync(
            key,
            "/api/v1/payments/authorizations",
            new string('a', 64),
            _ => Task.FromResult(new StoredIdempotentResponse(200, "{}", IsReplay: false)));

        var exception = await Assert.ThrowsAsync<IdempotencyConflictException>(() => store.ExecuteAsync(
            key,
            "/api/v1/payments/authorizations",
            new string('b', 64),
            _ =>
            {
                executions++;
                return Task.FromResult(new StoredIdempotentResponse(200, "{}", IsReplay: false));
            }));

        Assert.Equal("idempotency.payload_mismatch", exception.Code);
        Assert.Equal(0, executions);
    }

    private static BillingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new BillingDbContext(options);
    }
}
