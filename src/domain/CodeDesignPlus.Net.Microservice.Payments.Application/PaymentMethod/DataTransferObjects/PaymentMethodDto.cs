using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentMethod.DataTransferObjects;

/// <summary>
/// A way to pay through a payment provider.
/// </summary>
public class PaymentMethodDto : IDtoBase
{
    /// <summary>
    /// The identifier of the payment method.
    /// </summary>
    /// <example>8f14e45f-ceea-467a-9a2b-0c4d6e8f1a2b</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The code of the payment provider.
    /// </summary>
    /// <example>Wompi</example>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// The name of the payment method, to show to the payer.
    /// </summary>
    /// <example>PSE</example>
    public string Name { get; set; } = null!;

    /// <summary>
    /// The code of the payment method at the provider.
    /// </summary>
    /// <example>PSE</example>
    public string Code { get; set; } = null!;

    /// <summary>
    /// The type of payment method.
    /// </summary>
    public TypePaymentMethod Type { get; set; }

    /// <summary>
    /// Notes about the payment method, to show to the payer. May be <c>null</c>.
    /// </summary>
    /// <example>Debit from a savings or checking account of a Colombian bank.</example>
    public string? Comments { get; set; } = null!;
}
