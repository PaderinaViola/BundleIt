using EShopService.Bundles.Application.Abstractions.Messaging;
using EShopService.Bundles.Application.DTOs;
using EShopService.Bundles.Application.Features.Bundles.Commands;
using EShopService.Bundles.Application.Features.Bundles.Queries;
using EShopService.Bundles.Presentation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace EShopService.Bundles.Presentation.Controllers;

[ApiController]
[Route("api/v1/bundles")]
public sealed class BundlesController : ControllerBase
{
    private readonly ICommandHandler<CreateBundleCommand, Guid> _create;
    private readonly ICommandHandler<AddBundleItemCommand, BundleDto> _addItem;
    private readonly ICommandHandler<PublishBundleCommand, BundleDto> _publish;
    private readonly ICommandHandler<ArchiveBundleCommand, BundleDto> _archive;
    private readonly ICommandHandler<DeleteBundleCommand, bool> _delete;
    private readonly IQueryHandler<GetBundleByIdQuery, BundleDto?> _getById;
    private readonly IQueryHandler<GetAllBundlesQuery, IReadOnlyList<BundleDto>> _getAll;

    public BundlesController(
        ICommandHandler<CreateBundleCommand, Guid> create,
        ICommandHandler<AddBundleItemCommand, BundleDto> addItem,
        ICommandHandler<PublishBundleCommand, BundleDto> publish,
        ICommandHandler<ArchiveBundleCommand, BundleDto> archive,
        ICommandHandler<DeleteBundleCommand, bool> delete,
        IQueryHandler<GetBundleByIdQuery, BundleDto?> getById,
        IQueryHandler<GetAllBundlesQuery, IReadOnlyList<BundleDto>> getAll)
    {
        _create = create;
        _addItem = addItem;
        _publish = publish;
        _archive = archive;
        _delete = delete;
        _getById = getById;
        _getAll = getAll;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok(await _getAll.Handle(new GetAllBundlesQuery(), cancellationToken));

    [HttpGet("{bundleId:guid}")]
    public async Task<IActionResult> GetById(Guid bundleId, CancellationToken cancellationToken)
    {
        var bundle = await _getById.Handle(new GetBundleByIdQuery(bundleId), cancellationToken);
        return bundle is null ? NotFound() : Ok(bundle);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateBundleRequest request, CancellationToken cancellationToken)
    {
        var createdId = await _create.Handle(new CreateBundleCommand(
            request.PrimaryArtistId, request.Title, request.PackLicenseType,
            request.PersonalPrice, request.Currency, request.CommercialPrice,
            request.Description), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { bundleId = createdId }, createdId);
    }

    [HttpPost("{bundleId:guid}/items")]
    public async Task<IActionResult> AddItem(Guid bundleId, [FromBody] AddBundleItemRequest request, CancellationToken cancellationToken)
    {
        var updated = await _addItem.Handle(new AddBundleItemCommand(
            bundleId, request.ItemId, request.Name, request.LicenseType,
            request.Description, request.FileFormat, request.FileSizeBytes), cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{bundleId:guid}/publish")]
    public async Task<IActionResult> Publish(Guid bundleId, CancellationToken cancellationToken) =>
        Ok(await _publish.Handle(new PublishBundleCommand(bundleId), cancellationToken));

    [HttpPost("{bundleId:guid}/archive")]
    public async Task<IActionResult> Archive(Guid bundleId, CancellationToken cancellationToken) =>
        Ok(await _archive.Handle(new ArchiveBundleCommand(bundleId), cancellationToken));

    [HttpDelete("{bundleId:guid}")]
    public async Task<IActionResult> Delete(Guid bundleId, CancellationToken cancellationToken)
    {
        await _delete.Handle(new DeleteBundleCommand(bundleId), cancellationToken);
        return NoContent();
    }
}