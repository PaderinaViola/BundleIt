namespace EShopService.Billing.Presentation.Dtos;

public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record TaxIdDto(string CountryCode, string Number);

public sealed record BillingDetailsDto(
    string CompanyName,
    TaxIdDto TaxId,
    string AddressLine,
    string PostalCode,
    string City,
    string CountryCode);

public sealed record PurchaseAllocationDto(
    Guid PurchaseId,
    Guid BundleId,
    string LicenseType,
    int Quantity,
    MoneyDto AllocatedAmount);

public sealed record AuthorizePaymentRequest(
    Guid BuyerId,
    MoneyDto TotalAmount,
    string PaymentMethodToken,
    BillingDetailsDto? BillingDetails,
    PurchaseAllocationDto[] Allocations);

public sealed record PaymentAuthorizationResponse(
    Guid PaymentId,
    bool Authorized,
    string Status,
    string? ProviderReference,
    string? FailureReasonCode,
    DateTimeOffset ProcessedAtUtc);

public sealed record PaymentDetailsResponse(
    Guid PaymentId,
    Guid BuyerId,
    MoneyDto TotalAmount,
    string Status,
    Guid? InvoiceId,
    DateTimeOffset CreatedAtUtc);

public sealed record RefundPaymentRequest(
    Guid PurchaseId,
    MoneyDto RefundAmount,
    string Reason);

public sealed record RefundResponse(
    Guid RefundId,
    Guid PaymentId,
    Guid PurchaseId,
    MoneyDto RefundedAmount,
    string Status,
    DateTimeOffset RefundedAtUtc);

public sealed record RequestPayoutRequest(
    Guid ArtistId,
    MoneyDto RequestedAmount);

public sealed record PayoutResponse(
    Guid PayoutId,
    Guid ArtistId,
    MoneyDto Amount,
    string Status,
    DateTimeOffset RequestedAtUtc);
