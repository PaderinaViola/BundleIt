using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace EShopService.Billing.Presentation.Contracts;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MoneyDto
{
    [JsonPropertyName("amount")]
    [Required]
    [Range(typeof(decimal), "0.01", "1000000.00", ParseLimitsInInvariantCulture = true)]
    public required decimal Amount { get; init; }

    [JsonPropertyName("currency")]
    [Required]
    [RegularExpression("^[A-Z]{3}$")]
    [AllowedValues("PLN", "EUR", "USD", "GBP", "CHF", "JPY")]
    public required string Currency { get; init; }
}

public enum LicenseTypeDto
{
    Personal,
    Commercial
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaxIdDto
{
    [JsonPropertyName("countryCode")]
    [Required]
    [RegularExpression("^[A-Z]{2}$")]
    public required string CountryCode { get; init; }

    [JsonPropertyName("number")]
    [Required]
    [RegularExpression("^[A-Z0-9]{4,20}$")]
    public required string Number { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BillingDetailsDto
{
    [JsonPropertyName("companyName")]
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public required string CompanyName { get; init; }

    [JsonPropertyName("taxId")]
    [Required]
    public required TaxIdDto TaxId { get; init; }

    [JsonPropertyName("addressLine")]
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public required string AddressLine { get; init; }

    [JsonPropertyName("postalCode")]
    [Required]
    [RegularExpression("^[A-Za-z0-9 -]{2,12}$")]
    public required string PostalCode { get; init; }

    [JsonPropertyName("city")]
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public required string City { get; init; }

    [JsonPropertyName("countryCode")]
    [Required]
    [RegularExpression("^[A-Z]{2}$")]
    public required string CountryCode { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PurchaseAllocationItemDto
{
    [JsonPropertyName("purchaseId")]
    [Required]
    public required Guid PurchaseId { get; init; }

    [JsonPropertyName("bundleId")]
    [Required]
    public required Guid BundleId { get; init; }

    [JsonPropertyName("licenseType")]
    [Required]
    public required LicenseTypeDto LicenseType { get; init; }

    [JsonPropertyName("quantity")]
    [Required]
    [Range(1, 25)]
    public required int Quantity { get; init; }

    [JsonPropertyName("allocatedAmount")]
    [Required]
    public required MoneyDto AllocatedAmount { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AuthorizePaymentRequestDto
{
    [JsonPropertyName("buyerId")]
    [Required]
    public required Guid BuyerId { get; init; }

    [JsonPropertyName("totalAmount")]
    [Required]
    public required MoneyDto TotalAmount { get; init; }

    [JsonPropertyName("paymentMethodToken")]
    [Required]
    [StringLength(256, MinimumLength = 8)]
    public required string PaymentMethodToken { get; init; }

    [JsonPropertyName("billingDetails")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BillingDetailsDto? BillingDetails { get; init; }

    [JsonPropertyName("allocations")]
    [Required]
    [MinLength(1)]
    [MaxLength(25)]
    public required PurchaseAllocationItemDto[] Allocations { get; init; }
}

public enum PaymentStatusDto
{
    Pending,
    Authorized,
    Captured,
    Declined,
    Refunded,
    PartiallyRefunded
}

public sealed record PaymentAuthorizationResponseDto
{
    [JsonPropertyName("paymentId")]
    [Required]
    public required Guid PaymentId { get; init; }

    [JsonPropertyName("authorized")]
    [Required]
    public required bool Authorized { get; init; }

    [JsonPropertyName("status")]
    [Required]
    public required PaymentStatusDto Status { get; init; }

    [JsonPropertyName("providerReference")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProviderReference { get; init; }

    [JsonPropertyName("failureReasonCode")]
    public string? FailureReasonCode { get; init; }

    [JsonPropertyName("processedAtUtc")]
    [Required]
    public required DateTimeOffset ProcessedAtUtc { get; init; }
}

public sealed record PaymentDetailsResponseDto
{
    [JsonPropertyName("paymentId")]
    [Required]
    public required Guid PaymentId { get; init; }

    [JsonPropertyName("buyerId")]
    [Required]
    public required Guid BuyerId { get; init; }

    [JsonPropertyName("totalAmount")]
    [Required]
    public required MoneyDto TotalAmount { get; init; }

    [JsonPropertyName("status")]
    [Required]
    public required PaymentStatusDto Status { get; init; }

    [JsonPropertyName("invoiceId")]
    public Guid? InvoiceId { get; init; }

    [JsonPropertyName("createdAtUtc")]
    [Required]
    public required DateTimeOffset CreatedAtUtc { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RefundPaymentRequestDto
{
    [JsonPropertyName("purchaseId")]
    [Required]
    public required Guid PurchaseId { get; init; }

    [JsonPropertyName("refundAmount")]
    [Required]
    public required MoneyDto RefundAmount { get; init; }

    [JsonPropertyName("reason")]
    [Required]
    [StringLength(500, MinimumLength = 3)]
    public required string Reason { get; init; }
}

public enum RefundStatusDto
{
    Refunded,
    Failed
}

public sealed record RefundResponseDto
{
    [JsonPropertyName("refundId")]
    [Required]
    public required Guid RefundId { get; init; }

    [JsonPropertyName("paymentId")]
    [Required]
    public required Guid PaymentId { get; init; }

    [JsonPropertyName("purchaseId")]
    [Required]
    public required Guid PurchaseId { get; init; }

    [JsonPropertyName("refundedAmount")]
    [Required]
    public required MoneyDto RefundedAmount { get; init; }

    [JsonPropertyName("status")]
    [Required]
    public required RefundStatusDto Status { get; init; }

    [JsonPropertyName("refundedAtUtc")]
    [Required]
    public required DateTimeOffset RefundedAtUtc { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RequestPayoutRequestDto
{
    [JsonPropertyName("artistId")]
    [Required]
    public required Guid ArtistId { get; init; }

    [JsonPropertyName("requestedAmount")]
    [Required]
    public required MoneyDto RequestedAmount { get; init; }
}

public enum PayoutStatusDto
{
    Pending,
    Processing,
    Paid,
    Rejected
}

public sealed record PayoutResponseDto
{
    [JsonPropertyName("payoutId")]
    [Required]
    public required Guid PayoutId { get; init; }

    [JsonPropertyName("artistId")]
    [Required]
    public required Guid ArtistId { get; init; }

    [JsonPropertyName("amount")]
    [Required]
    public required MoneyDto Amount { get; init; }

    [JsonPropertyName("status")]
    [Required]
    public required PayoutStatusDto Status { get; init; }

    [JsonPropertyName("requestedAtUtc")]
    [Required]
    public required DateTimeOffset RequestedAtUtc { get; init; }
}

public sealed record ProblemDetailsDto
{
    [JsonPropertyName("type")]
    [Required]
    public required string Type { get; init; }

    [JsonPropertyName("title")]
    [Required]
    public required string Title { get; init; }

    [JsonPropertyName("status")]
    [Required]
    public required int Status { get; init; }

    [JsonPropertyName("detail")]
    [Required]
    public required string Detail { get; init; }

    [JsonPropertyName("instance")]
    [Required]
    public required string Instance { get; init; }

    [JsonPropertyName("errorCode")]
    [Required]
    public required string ErrorCode { get; init; }

    [JsonPropertyName("traceId")]
    [Required]
    [RegularExpression("^[0-9a-f]{32}$")]
    public required string TraceId { get; init; }

    [JsonPropertyName("errors")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProblemDetailsFieldErrorDto[]? Errors { get; init; }
}

public sealed record ProblemDetailsFieldErrorDto
{
    [JsonPropertyName("pointer")]
    [Required]
    public required string Pointer { get; init; }

    [JsonPropertyName("code")]
    [Required]
    public required string Code { get; init; }

    [JsonPropertyName("detail")]
    [Required]
    public required string Detail { get; init; }
}
