using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payment.DataTransferObjects;

/// <summary>
/// A payment charged to the platform's own collection account (a license order): where it went through, how it ended
/// and what the provider kept. It carries no document of the buyer and no raw answer of the provider.
/// </summary>
// Como PaymentSummaryDto, nunca lleva el documento del comprador ni las respuestas crudas del proveedor: el mapeo lista
// cada campo (MapsterConfigPayment) y PaymentSummaryDtoHasNoSecretsTest recorre también este tipo.
public class PlatformPaymentDto : IDtoBase
{
    /// <summary>
    /// The identifier of the payment.
    /// </summary>
    /// <example>e3b0c442-98fc-4c14-9afb-f4c8996fb924</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The module that asked for it: <c>Licenses</c> for every license order.
    /// </summary>
    /// <example>Licenses</example>
    public string Module { get; set; } = null!;

    /// <summary>
    /// The record of the module it charges: the identifier of the license order.
    /// </summary>
    /// <example>2c4e6a8b-0d1f-4a3c-9e5b-7d9f1b3d5e7a</example>
    public Guid ReferenceId { get; set; }

    /// <summary>
    /// What it charges, as the module described it.
    /// </summary>
    /// <example>Standard license, 12 months, Conjunto Residencial Los Almendros</example>
    public string Description { get; set; } = null!;

    /// <summary>
    /// The name of the buyer. Never their document.
    /// </summary>
    /// <example>Carlos Andrés Ramírez</example>
    public string BuyerName { get; set; } = null!;

    /// <summary>
    /// How the payment stands.
    /// </summary>
    public PaymentStatus Status { get; set; }

    /// <summary>
    /// Why it did not go through; <c>None</c> while it is open or when it succeeded.
    /// </summary>
    public PaymentFailureReason FailureReason { get; set; }

    /// <summary>
    /// What the bank or the provider said when it did not go through, as they said it. May be <c>null</c>.
    /// </summary>
    /// <example>Fondos insuficientes</example>
    public string? ProviderMessage { get; set; }

    /// <summary>
    /// Whether the provider approved it after the platform had closed it as failed or expired.
    /// </summary>
    /// <example>false</example>
    public bool ApprovedLate { get; set; }

    /// <summary>
    /// The code of the provider that processed it.
    /// </summary>
    /// <example>Wompi</example>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// The payment method the payer chose on the provider's page. <c>null</c> until the provider reports it.
    /// </summary>
    /// <example>NEQUI</example>
    public string? PaymentMethodType { get; set; }

    /// <summary>
    /// The identifier of the transaction at the provider. <c>null</c> until the provider reports it.
    /// </summary>
    /// <example>15432-1784129870-48213</example>
    public string? ProviderTransactionId { get; set; }

    /// <summary>
    /// When it was started.
    /// </summary>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// When it last changed: for a closed payment, when it closed.
    /// </summary>
    public Instant? UpdatedAt { get; set; }

    /// <summary>
    /// What was charged, tax included, in minor units: the gross asked of the buyer.
    /// </summary>
    public Money Total { get; set; } = null!;

    /// <summary>
    /// What the provider captured. <c>null</c> unless it succeeded.
    /// </summary>
    public Money? CapturedAmount { get; set; }

    /// <summary>
    /// The commission the provider keeps, without its tax. <c>null</c> while it is not known.
    /// </summary>
    public Money? ProviderFee { get; set; }

    /// <summary>
    /// The tax on the commission. <c>null</c> while it is not known.
    /// </summary>
    public Money? ProviderFeeTax { get; set; }

    /// <summary>
    /// What reaches the account: the captured amount less the commission and its tax. <c>null</c> while the commission is not known.
    /// </summary>
    public Money? NetAmount { get; set; }

    /// <summary>
    /// Where the commission came from: <c>Reported</c> by the provider, or <c>Calculated</c> from the rates of the collection account. <c>null</c> while it is not known.
    /// </summary>
    /// <example>Reported</example>
    public string? FeeSource { get; set; }
}
