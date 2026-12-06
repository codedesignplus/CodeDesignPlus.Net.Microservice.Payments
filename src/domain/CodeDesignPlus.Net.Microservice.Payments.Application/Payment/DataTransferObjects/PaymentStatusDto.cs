namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payment.DataTransferObjects;

/// <summary>
/// How a payment stands, for the page the provider returns the payer to.
/// </summary>
public class PaymentStatusDto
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
    /// What the provider captured, in minor units with its currency. <c>null</c> unless the payment succeeded.
    /// </summary>
    public Net.ValueObjects.Financial.Money? CapturedAmount { get; set; }

    /// <summary>
    /// The code of the provider that processes the payment.
    /// </summary>
    /// <example>Wompi</example>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// Builds the status of a payment.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <returns>Its status.</returns>
    public static PaymentStatusDto From(PaymentAggregate payment) => new()
    {
        Id = payment.Id,
        Status = payment.Status,
        CapturedAmount = payment.CapturedAmount,
        Provider = payment.Provider
    };
}
