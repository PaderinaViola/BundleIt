namespace EShopService.Bundles.Domain.Exceptions;

public sealed class InvalidBundleLicenseTypeException : DomainException
{
    public string LicenseType { get; }

    public InvalidBundleLicenseTypeException(string licenseType)
        : base("bundle.invalid_license_type", $"'{licenseType}' is not a supported bundle license type.") =>
        LicenseType = licenseType;
}
