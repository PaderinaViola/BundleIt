namespace EShopService.Bundles.Domain.Exceptions;

public sealed class DuplicateBundleItemException : DomainException
{
    public Guid ItemId { get; }

    public DuplicateBundleItemException(Guid itemId)
        : base("bundles.duplicate_item", $"Bundle item '{itemId}' already exists in this bundle.") =>
        ItemId = itemId;
}
