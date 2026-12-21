using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// The gateway paid the beneficiary: the money left the tenant's collection account.
/// </summary>
/// <remarks>
/// Carries what the gateway charged exactly as it reported it (<see cref="Charges"/>), never an estimate: the module that
/// asked for the payout closes its document with it and the books post the tariff from it. Carries no bank account.
/// </remarks>
[EventKey<PayoutAggregate>(1, "PayoutCompletedDomainEvent")]
public class PayoutCompletedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    string module,
    Guid referenceId,
    PayoutPurpose purpose,
    string provider,
    string? providerTransactionId,
    Money amount,
    PayoutCharges? charges,
    Instant completedAt,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant whose collection account paid.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Module that asked for the payout.
    /// </summary>
    public string Module { get; } = module;

    /// <summary>
    /// Id of what was paid in that module.
    /// </summary>
    public Guid ReferenceId { get; } = referenceId;

    /// <summary>
    /// Why the money left the account.
    /// </summary>
    public PayoutPurpose Purpose { get; } = purpose;

    /// <summary>
    /// Code of the gateway that paid it.
    /// </summary>
    public string Provider { get; } = provider;

    /// <summary>
    /// Id of the transaction at the gateway: the support of the payment.
    /// </summary>
    public string? ProviderTransactionId { get; } = providerTransactionId;

    /// <summary>
    /// What reached the beneficiary.
    /// </summary>
    public Money Amount { get; } = amount;

    /// <summary>
    /// What the gateway charged, as it reported it; null when it did not report it.
    /// </summary>
    public PayoutCharges? Charges { get; } = charges;

    /// <summary>
    /// When the gateway applied it.
    /// </summary>
    public Instant CompletedAt { get; } = completedAt;

    /// <summary>
    /// Builds the event.
    /// </summary>
    /// <returns>The event.</returns>
    public static PayoutCompletedDomainEvent Create(Guid aggregateId, Guid tenant, string module, Guid referenceId, PayoutPurpose purpose, string provider, string? providerTransactionId, Money amount, PayoutCharges? charges, Instant completedAt)
        => new(aggregateId, tenant, module, referenceId, purpose, provider, providerTransactionId, amount, charges, completedAt);
}
