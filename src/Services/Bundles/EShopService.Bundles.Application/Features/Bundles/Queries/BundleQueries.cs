using EShopService.Bundles.Application.Abstractions.Messaging;
using EShopService.Bundles.Application.DTOs;
using EShopService.Bundles.Application.Features.Bundles.Commands;
using EShopService.Bundles.Application.Repositories;
using EShopService.Bundles.Domain.ValueObjects;

namespace EShopService.Bundles.Application.Features.Bundles.Queries;

public sealed record GetBundleByIdQuery(Guid BundleId) : IQuery<BundleDto?>;

internal sealed class GetBundleByIdQueryHandler : IQueryHandler<GetBundleByIdQuery, BundleDto?>
{
    private readonly IBundleRepository _repository;

    public GetBundleByIdQueryHandler(IBundleRepository repository) => _repository = repository;

    public async Task<BundleDto?> Handle(GetBundleByIdQuery query, CancellationToken cancellationToken = default)
    {
        var bundle = await _repository.GetByIdReadOnlyAsync(new BundleId(query.BundleId), cancellationToken);
        return bundle is null ? null : BundleDtoMapper.Map(bundle);
    }
}

public sealed record GetAllBundlesQuery : IQuery<IReadOnlyList<BundleDto>>;

internal sealed class GetAllBundlesQueryHandler : IQueryHandler<GetAllBundlesQuery, IReadOnlyList<BundleDto>>
{
    private readonly IBundleRepository _repository;

    public GetAllBundlesQueryHandler(IBundleRepository repository) => _repository = repository;

    public async Task<IReadOnlyList<BundleDto>> Handle(
        GetAllBundlesQuery query,
        CancellationToken cancellationToken = default)
    {
        var bundles = await _repository.GetAllAsync(cancellationToken);
        return bundles.Select(BundleDtoMapper.Map).ToList();
    }
}
