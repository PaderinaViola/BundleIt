using EShopService.Billing.Domain.ValueObjects;

namespace EShopService.Billing.Domain.Exceptions;

public sealed class PaymentAmountMismatchException : DomainException
{
    public Money ExpectedAmount { get; }
    public Money ActualAmount { get; }

    public PaymentAmountMismatchException(Money expectedAmount, Money actualAmount)
        : base(
            "payment_amount_mismatch",
            $"The captured amount '{actualAmount}' does not match the expected amount '{expectedAmount}'.")
    {
        ExpectedAmount = expectedAmount;
        ActualAmount = actualAmount;
    }
}

public sealed class PaymentDeadlineExceededException : DomainException
{
    public PurchaseId PurchaseId { get; }

    public PaymentDeadlineExceededException(PurchaseId purchaseId)
        : base("payment_deadline_exceeded", $"The payment deadline for purchase '{purchaseId.Value}' has expired.") =>
        PurchaseId = purchaseId;
}

public sealed class PaymentDeclinedByProviderException : DomainException
{
    public PaymentDeclinedByProviderException()
        : base("payment_declined_by_provider", "The payment provider declined the payment.")
    {
    }
}

public sealed class PaymentGatewayUnavailableException : DomainException
{
    public PaymentGatewayUnavailableException()
        : base("payment_gateway_unavailable", "The payment gateway is temporarily unavailable.")
    {
    }
}

public sealed class IdempotencyKeyConflictException : DomainException
{
    public IdempotencyKeyConflictException(Guid idempotencyKey)
        : base("billing.idempotency_key_conflict",
            $"The Idempotency-Key '{idempotencyKey}' was already used with different parameters.")
    {
    }
}

public sealed class IdempotencyConflictException : DomainException
{
    public IdempotencyConflictException(Guid idempotencyKey)
        : base("idempotency.payload_mismatch",
            $"The Idempotency-Key '{idempotencyKey}' was already used with a different request payload.")
    {
    }
}

public sealed class IdempotencyRequestInProgressException : DomainException
{
    public IdempotencyRequestInProgressException()
        : base("idempotency.request_in_progress", "A request with this idempotency key is still being processed.")
    {
    }
}

public sealed class PaymentNotFoundException : DomainException
{
    public PaymentNotFoundException(Guid paymentId)
        : base("billing.payment_not_found", $"Payment with id '{paymentId}' was not found.")
    {
    }
}

public sealed class MissingIdempotencyKeyException : DomainException
{
    public MissingIdempotencyKeyException()
        : base("idempotency.key_required",
            "The Idempotency-Key header is required for this operation.")
    {
    }
}

public sealed class InvalidIdempotencyKeyException : DomainException
{
    public InvalidIdempotencyKeyException()
        : base("idempotency.key_invalid",
            "The Idempotency-Key header must contain a UUID.")
    {
    }
}
