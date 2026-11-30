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
