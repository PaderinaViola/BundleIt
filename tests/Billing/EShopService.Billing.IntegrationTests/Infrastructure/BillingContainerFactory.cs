using EShopService.Billing.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace EShopService.Billing.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class BillingIntegrationCollection : ICollectionFixture<BillingContainerFactory>
{
    public const string Name = "BillingIntegration";
}

public sealed class BillingContainerFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _msSqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    private readonly RedisContainer _redisContainer = new RedisBuilder("redis:7-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _msSqlContainer.StartAsync(),
            _redisContainer.StartAsync());

        _ = Services;
        await Services.ApplyBillingMigrationsAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sqlConnectionBuilder = new SqlConnectionStringBuilder(_msSqlContainer.GetConnectionString())
        {
            InitialCatalog = "EShopBillingDb",
            Encrypt = false,
            TrustServerCertificate = true
        };
        var billingConnectionString = sqlConnectionBuilder.ConnectionString;
        var redisConnectionString = _redisContainer.GetConnectionString();

        builder.UseEnvironment("Testing");
        builder.UseSetting("Persistence:UseInMemoryDatabase", "false");
        builder.UseSetting("ConnectionStrings:BillingDb", billingConnectionString);
        builder.UseSetting("ConnectionStrings:Redis", redisConnectionString);

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "false",
                ["ConnectionStrings:BillingDb"] = billingConnectionString,
                ["ConnectionStrings:Redis"] = redisConnectionString
            });
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(
            _msSqlContainer.DisposeAsync().AsTask(),
            _redisContainer.DisposeAsync().AsTask());
    }
}

