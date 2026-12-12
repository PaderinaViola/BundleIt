using EShopService.Bundles.Application.Abstractions.Messaging;
using EShopService.Bundles.Application.DTOs;
using EShopService.Bundles.Application.Repositories;
using EShopService.Bundles.Domain.Aggregates;
using EShopService.Bundles.Domain.Exceptions;
using EShopService.Bundles.Domain.ValueObjects;

namespace EShopService.Bundles.Application.Features.Bundles.Commands;

public sealed record CreateBundleCommand(
    Guid PrimaryArtistId,
    string Title,
    string PackLicenseType,
    decimal PersonalPrice,
    string Currency,
    decimal? CommercialPrice = null,
    string Description = "Digital asset bundle") : ICommand<Guid>;

internal sealed class CreateBundleCommandHandler : ICommandHandler<CreateBundleCommand, Guid>
{
    private readonly IBundleRepository _repository;

    public CreateBundleCommandHandler(IBundleRepository repository) => _repository = repository;

    public async Task<Guid> Handle(CreateBundleCommand command, CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<LicenseType>(command.PackLicenseType, ignoreCase: true, out var licenseType) ||
            !Enum.IsDefined(licenseType))
        {
            throw new InvalidBundleLicenseTypeException(command.PackLicenseType);
        }

        var artistId = new ArtistId(command.PrimaryArtistId);
        var personalPrice = Money.Of(command.PersonalPrice, command.Currency);
        var commercialPrice = command.CommercialPrice is null
            ? null
            : Money.Of(command.CommercialPrice.Value, command.Currency);

        var bundle = licenseType switch
        {
            LicenseType.Personal => Bundle.CreatePersonal(
                artistId, command.Title, personalPrice, command.Description),
            LicenseType.Commercial => Bundle.CreateCommercial(
                artistId, command.Title, personalPrice, commercialPrice, command.Description),
            _ => throw new InvalidBundleLicenseTypeException(command.PackLicenseType)
        };

        await _repository.AddAsync(bundle, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return bundle.Id.Value;
    }
}

public sealed record AddBundleItemCommand(
    Guid BundleId,
    Guid ItemId,
    string Name,
    string LicenseType,
    string Description = "Digital bundle asset",
    string FileFormat = "ZIP",
    long FileSizeBytes = 1024) : ICommand<BundleDto>;

internal sealed class AddBundleItemCommandHandler : ICommandHandler<AddBundleItemCommand, BundleDto>
{
    private readonly IBundleRepository _repository;

    public AddBundleItemCommandHandler(IBundleRepository repository) => _repository = repository;

    public async Task<BundleDto> Handle(AddBundleItemCommand command, CancellationToken cancellationToken = default)
    {
        var bundle = await GetBundle(command.BundleId, cancellationToken);
        bundle.AddItem(
            new BundleItemId(command.ItemId),
            command.Name,
            Enum.Parse<LicenseType>(command.LicenseType, true),
            command.Description,
            command.FileFormat,
            command.FileSizeBytes);

        await _repository.SaveChangesAsync(cancellationToken);
        return BundleDtoMapper.Map(bundle);
    }

    private async Task<Bundle> GetBundle(Guid id, CancellationToken cancellationToken) =>
        await _repository.GetByIdAsync(new BundleId(id), cancellationToken)
        ?? throw new KeyNotFoundException($"Bundle '{id}' was not found.");
}

public sealed record PublishBundleCommand(Guid BundleId) : ICommand<BundleDto>;

internal sealed class PublishBundleCommandHandler : ICommandHandler<PublishBundleCommand, BundleDto>
{
    private readonly IBundleRepository _repository;

    public PublishBundleCommandHandler(IBundleRepository repository) => _repository = repository;

    public async Task<BundleDto> Handle(PublishBundleCommand command, CancellationToken cancellationToken = default)
    {
        var bundle = await _repository.GetByIdAsync(new BundleId(command.BundleId), cancellationToken)
            ?? throw new KeyNotFoundException($"Bundle '{command.BundleId}' was not found.");

        bundle.Publish();
        await _repository.SaveChangesAsync(cancellationToken);
        return BundleDtoMapper.Map(bundle);
    }
}

public sealed record ArchiveBundleCommand(Guid BundleId) : ICommand<BundleDto>;

internal sealed class ArchiveBundleCommandHandler : ICommandHandler<ArchiveBundleCommand, BundleDto>
{
    private readonly IBundleRepository _repository;

    public ArchiveBundleCommandHandler(IBundleRepository repository) => _repository = repository;

    public async Task<BundleDto> Handle(ArchiveBundleCommand command, CancellationToken cancellationToken = default)
    {
        var bundle = await _repository.GetByIdAsync(new BundleId(command.BundleId), cancellationToken)
            ?? throw new KeyNotFoundException($"Bundle '{command.BundleId}' was not found.");

        bundle.Archive();
        await _repository.SaveChangesAsync(cancellationToken);
        return BundleDtoMapper.Map(bundle);
    }
}

public sealed record DeleteBundleCommand(Guid BundleId) : ICommand<bool>;

internal sealed class DeleteBundleCommandHandler : ICommandHandler<DeleteBundleCommand, bool>
{
    private readonly IBundleRepository _repository;

    public DeleteBundleCommandHandler(IBundleRepository repository) => _repository = repository;

    public async Task<bool> Handle(DeleteBundleCommand command, CancellationToken cancellationToken = default)
    {
        var bundle = await _repository.GetByIdAsync(new BundleId(command.BundleId), cancellationToken)
            ?? throw new KeyNotFoundException($"Bundle '{command.BundleId}' was not found.");

        bundle.EnsureCanBeDeleted();
        await _repository.DeleteAsync(bundle, cancellationToken);
        return true;
    }
}

internal static class BundleDtoMapper
{
    public static BundleDto Map(Bundle bundle) => new(
        bundle.Id.Value,
        bundle.PrimaryArtistId.Value,
        bundle.Title,
        bundle.Description,
        bundle.PackLicenseType.ToString(),
        bundle.PersonalPrice.Amount,
        bundle.PersonalPrice.Currency,
        bundle.CommercialPrice?.Amount,
        bundle.Status.ToString(),
        bundle.CreatedAtUtc,
        bundle.PublishedAtUtc,
        bundle.Items.Select(item => new BundleItemDto(
            item.ItemId.Value,
            item.Name,
            item.Description,
            item.License.ToString(),
            item.FileFormat,
            item.FileSizeBytes,
            item.IsReported,
            item.AddedAtUtc)).ToList(),
        bundle.CoopArtists.Select(artist => artist.Value).ToList());
}
