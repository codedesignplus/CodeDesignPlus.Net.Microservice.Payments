using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payment.DataTransferObjects;

/// <summary>
/// A payment as an administrator sees it: how much, for what, how it stands and how it was paid. It carries no card
/// data, no document of the buyer and no raw answer of the provider.
/// </summary>
// Existe porque PaymentDto no se puede publicar: lleva las respuestas crudas del proveedor (InitiateResponse y
// FinalResponse), cuyo contenido decide el proveedor. Cualquier campo que se añada aquí viaja al navegador de quien tenga
// permiso de consulta: antes de añadir uno, mirar PaymentSummaryDtoHasNoSecretsTest, que rechaza por reflexión una lista
// de nombres prohibidos, también anidados.
public class PaymentSummaryDto : IDtoBase
{
    /// <summary>
    /// The identifier of the payment.
    /// </summary>
    /// <example>e3b0c442-98fc-4c14-9afb-f4c8996fb924</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The module that started the payment.
    /// </summary>
    /// <example>Parking</example>
    public string Module { get; set; } = null!;

    /// <summary>
    /// The identifier of the record of the module the payment is for (an invoice or a booking, for example).
    /// </summary>
    /// <example>6a1f3c5e-7b9d-4f2a-8c4e-1d3f5a7b9c2e</example>
    public Guid ReferenceId { get; set; }

    /// <summary>
    /// How the payment stands.
    /// </summary>
    public PaymentStatus Status { get; set; }

    /// <summary>
    /// The amount charged, in minor units with its currency.
    /// </summary>
    public Net.ValueObjects.Financial.Money Total { get; set; } = null!;

    /// <summary>
    /// The description the payment was started with.
    /// </summary>
    /// <example>Parking space booking, 15 Jul 2027</example>
    public string Description { get; set; } = null!;

    /// <summary>
    /// The code of the provider that processed the payment.
    /// </summary>
    /// <example>Wompi</example>
    public string PaymentProvider { get; set; } = null!;

    /// <summary>
    /// When the payment was started. Compare it with now to find payments that have been in progress for hours.
    /// </summary>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// The payment method the payer chose on the provider's page. <c>null</c> until the provider reports it.
    /// </summary>
    /// <example>PSE</example>
    public string? PaymentMethodType { get; set; }

    /// <summary>
    /// The name of the buyer. Never their document.
    /// </summary>
    /// <example>Carlos Andrés Ramírez</example>
    public string BuyerName { get; set; } = null!;
}
