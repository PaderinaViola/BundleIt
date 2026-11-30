namespace EShopService.Bundles.Domain.Exceptions;

public sealed class BundleDeletionNotAllowedException : DomainException
{
    public BundleDeletionNotAllowedException(Guid bundleId, string status)
        : base(
            "bundle.deletion_not_allowed",
            $"Bundle '{bundleId}' cannot be deleted while it is '{status}'.")
    {
    }
}
