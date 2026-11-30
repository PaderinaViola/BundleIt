namespace EShopService.Billing.Domain.ValueObjects;

public readonly record struct PaymentId(Guid Value)
{
    public static PaymentId New() => new(Guid.NewGuid());
}

public readonly record struct PurchaseId(Guid Value)
{
    public static PurchaseId New() => new(Guid.NewGuid());
}

public readonly record struct RefundId(Guid Value)
{
    public static RefundId New() => new(Guid.NewGuid());
}

public sealed record Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Money cannot be negative.");

        var normalizedCurrency = (currency ?? string.Empty).Trim().ToUpperInvariant();
        if (normalizedCurrency.Length != 3)
            throw new ArgumentException("Currency must be an ISO 4217 code.", nameof(currency));

        return new Money(amount, normalizedCurrency);
    }

    public override string ToString() => $"{Amount} {Currency}";
}

public sealed record PaymentReceipt
{
    public PaymentId PaymentId { get; }
    public PurchaseId PurchaseId { get; }
    public Money CapturedAmount { get; }
    public DateTimeOffset ProcessedAtUtc { get; }

    public PaymentReceipt(
        PaymentId paymentId,
        PurchaseId purchaseId,
        Money capturedAmount,
        DateTimeOffset processedAtUtc)
    {
        PaymentId = paymentId;
        PurchaseId = purchaseId;
        CapturedAmount = capturedAmount;
        ProcessedAtUtc = processedAtUtc;
    }
}

public sealed record RefundReceipt
{
    public RefundId RefundId { get; }
    public PaymentId OriginalPaymentId { get; }
    public Money RefundedAmount { get; }
    public DateTimeOffset RefundedAtUtc { get; }

    public RefundReceipt(
        RefundId refundId,
        PaymentId originalPaymentId,
        Money refundedAmount,
        DateTimeOffset refundedAtUtc)
    {
        RefundId = refundId;
        OriginalPaymentId = originalPaymentId;
        RefundedAmount = refundedAmount;
        RefundedAtUtc = refundedAtUtc;
    }
}
