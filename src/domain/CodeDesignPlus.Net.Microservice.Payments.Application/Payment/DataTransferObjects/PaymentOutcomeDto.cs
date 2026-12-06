namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payment.DataTransferObjects;

/// <summary>
/// How a payment ended, for the screen that tells the payer why it did not go through. It carries no card data and no
/// raw answer of the provider.
/// </summary>
public class PaymentOutcomeDto
{
    /// <summary>
    /// The identifier of the payment.
    /// </summary>
    /// <example>e3b0c442-98fc-4c14-9afb-f4c8996fb924</example>
    public Guid Id { get; set; }

    /// <summary>
    /// How the payment stands.
    /// </summary>
    public PaymentStatus Status { get; set; }

    /// <summary>
    /// Why it did not succeed; <c>None</c> while it is in progress, when it succeeded or when it closed before the reason
    /// was known.
    /// </summary>
    public PaymentFailureReason FailureReason { get; set; }

    /// <summary>
    /// What the bank or the provider said, as they said it. <c>null</c> when they said nothing.
    /// </summary>
    /// <example>Fondos insuficientes</example>
    public string? ProviderMessage { get; set; }

    /// <summary>
    /// Until when the payer can try again on the provider's page after a declined attempt; set while the status is
    /// <c>AwaitingRetry</c> and kept afterwards.
    /// </summary>
    public Instant? RetryWindowEndsAt { get; set; }

    /// <summary>
    /// Builds the outcome of a payment.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <returns>Its outcome.</returns>
    public static PaymentOutcomeDto From(PaymentAggregate payment) => new()
    {
        Id = payment.Id,
        Status = payment.Status,
        FailureReason = payment.FailureReason,
        ProviderMessage = payment.ProviderMessage,
        RetryWindowEndsAt = payment.RetryWindowEndsAt
    };
}
