using EShopService.Bundles.Application.Abstractions.Messaging;
using EShopService.Bundles.Application.DTOs;
using EShopService.Bundles.Application.Features.Bundles.Commands;
using EShopService.Bundles.Application.Features.Bundles.Queries;
using EShopService.Bundles.Application.Repositories;
using EShopService.Bundles.Domain.Aggregates;
using EShopService.Bundles.Domain.Exceptions;
using EShopService.Bundles.Domain.ValueObjects;
using EShopService.Bundles.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EShopService.Bundles.Application.Tests;

public sealed class BundleCommandHandlersTests
{
    [Fact]
    public async Task CreateBundle_returns_created_id_and_persists_aggregate()
    {
        var repository = new InMemoryBundleRepository();
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<ICommandHandler<CreateBundleCommand, Guid>>();
        var command = new CreateBundleCommand(
            Guid.NewGuid(), "Inktober", "Commercial", 20m, "EUR", 40m);

        var createdId = await handler.Handle(command);

        Assert.NotEqual(Guid.Empty, createdId);
        Assert.Equal(createdId, repository.StoredBundle?.Id.Value);
        Assert.Equal("Inktober", repository.StoredBundle?.Title);
        Assert.Equal(LicenseType.Commercial, repository.StoredBundle?.PackLicenseType);
        Assert.Equal(Money.Of(40m, "EUR"), repository.StoredBundle?.CommercialPrice);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateBundle_with_case_insensitive_personal_license_uses_personal_factory()
    {
        var repository = new InMemoryBundleRepository();
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<ICommandHandler<CreateBundleCommand, Guid>>();
        var command = new CreateBundleCommand(
            Guid.NewGuid(), "Personal Pack", "pErSoNaL", 20m, "EUR", null);

        await handler.Handle(command);

        Assert.Equal(LicenseType.Personal, repository.StoredBundle?.PackLicenseType);
        Assert.Null(repository.StoredBundle?.CommercialPrice);
    }

    [Fact]
    public async Task CreateBundle_with_invalid_license_throws_domain_exception()
    {
        var repository = new InMemoryBundleRepository();
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<ICommandHandler<CreateBundleCommand, Guid>>();
        var command = new CreateBundleCommand(
            Guid.NewGuid(), "Invalid Pack", "Invalid", 20m, "EUR", null);

        var exception = await Assert.ThrowsAnyAsync<DomainException>(() => handler.Handle(command));

        Assert.Equal("bundle.invalid_license_type", exception.Code);
        Assert.Null(repository.StoredBundle);
    }

    [Fact]
    public async Task PublishBundle_uses_tracked_aggregate_and_saves_domain_transition()
    {
        var bundle = CreateBundle();
        bundle.AddItem(BundleItemId.New(), "Brushes", LicenseType.Personal);
        var repository = new InMemoryBundleRepository(bundle);
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<ICommandHandler<PublishBundleCommand, BundleDto>>();

        var result = await handler.Handle(new PublishBundleCommand(bundle.Id.Value));

        Assert.Equal("Published", result.Status);
        Assert.Same(bundle, repository.LastLoadedBundle);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteBundle_checks_domain_precondition_before_removal()
    {
        var bundle = CreateBundle();
        bundle.AddItem(BundleItemId.New(), "Brushes", LicenseType.Personal);
        bundle.Publish();
        var repository = new InMemoryBundleRepository(bundle);
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<ICommandHandler<DeleteBundleCommand, bool>>();

        await Assert.ThrowsAsync<BundleDeletionNotAllowedException>(
            () => handler.Handle(new DeleteBundleCommand(bundle.Id.Value)));

        Assert.Equal(0, repository.DeleteCount);
        Assert.Same(bundle, repository.StoredBundle);
    }

    [Fact]
    public async Task GetBundleById_uses_read_only_lookup_and_projects_dto()
    {
        var bundle = CreateBundle();
        var repository = new InMemoryBundleRepository(bundle);
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<IQueryHandler<GetBundleByIdQuery, BundleDto?>>();

        var result = await handler.Handle(new GetBundleByIdQuery(bundle.Id.Value));

        Assert.NotNull(result);
        Assert.Equal(bundle.Id.Value, result.BundleId);
        Assert.Equal(1, repository.ReadOnlyLookupCount);
        Assert.Equal(0, repository.TrackedLookupCount);
    }

    [Fact]
    public async Task GetAllBundles_returns_projected_dtos()
    {
        var bundle = CreateBundle();
        var repository = new InMemoryBundleRepository(bundle);
        using var provider = CreateProvider(repository);
        var handler = provider.GetRequiredService<IQueryHandler<GetAllBundlesQuery, IReadOnlyList<BundleDto>>>();

        var result = await handler.Handle(new GetAllBundlesQuery());

        var dto = Assert.Single(result);
        Assert.Equal(bundle.Id.Value, dto.BundleId);
        Assert.Equal(bundle.PersonalPrice.Amount, dto.PersonalPrice);
        Assert.Equal(1, repository.ListQueryCount);
    }

    private static Bundle CreateBundle() =>
        new(ArtistId.New(), "Draft Bundle", LicenseType.Personal, Money.Of(12m, "EUR"));

    private static ServiceProvider CreateProvider(IBundleRepository repository)
    {
        var services = new ServiceCollection();
        services.AddApplicationHandlers();
        services.AddSingleton<IBundleRepository>(repository);
        return services.BuildServiceProvider();
    }

    private sealed class InMemoryBundleRepository(Bundle? storedBundle = null) : IBundleRepository
    {
        public Bundle? StoredBundle { get; private set; } = storedBundle;
        public Bundle? LastLoadedBundle { get; private set; }
        public int SaveChangesCount { get; private set; }
        public int DeleteCount { get; private set; }
        public int TrackedLookupCount { get; private set; }
        public int ReadOnlyLookupCount { get; private set; }
        public int ListQueryCount { get; private set; }

        public Task<Bundle?> GetByIdAsync(BundleId id, CancellationToken cancellationToken = default)
        {
            TrackedLookupCount++;
            LastLoadedBundle = StoredBundle?.Id == id ? StoredBundle : null;
            return Task.FromResult(LastLoadedBundle);
        }

        public Task<Bundle?> GetByIdReadOnlyAsync(BundleId id, CancellationToken cancellationToken = default)
        {
            ReadOnlyLookupCount++;
            return Task.FromResult(StoredBundle?.Id == id ? StoredBundle : null);
        }

        public Task<IReadOnlyList<Bundle>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            ListQueryCount++;
            return Task.FromResult<IReadOnlyList<Bundle>>(StoredBundle is null ? [] : [StoredBundle]);
        }

        public Task AddAsync(Bundle bundle, CancellationToken cancellationToken = default)
        {
            StoredBundle = bundle;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.CompletedTask;
        }

        public Task SaveAsync(Bundle bundle, CancellationToken cancellationToken = default)
        {
            StoredBundle = bundle;
            SaveChangesCount++;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Bundle bundle, CancellationToken cancellationToken = default)
        {
            DeleteCount++;
            StoredBundle = null;
            return Task.CompletedTask;
        }
    }
}
