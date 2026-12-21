namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A tenant connected the payouts of its collection account: from now on it can pay third parties through its gateway.
/// Carries no credential.
/// </summary>
[EventKey<MerchantAccountAggregate>(1, "MerchantAccountPayoutsConnectedDomainEvent")]
public class MerchantAccountPayoutsConnectedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    string provider,
    string sourceAccountId,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// The tenant that owns the account.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Code of the gateway of the account.
    /// </summary>
    public string Provider { get; } = provider;

    /// <summary>
    /// Id at the gateway of the account the payouts are paid from.
    /// </summary>
    public string SourceAccountId { get; } = sourceAccountId;

    /// <summary>
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The account.</param>
    /// <param name="tenant">The tenant that owns it.</param>
    /// <param name="provider">Code of its gateway.</param>
    /// <param name="sourceAccountId">Id at the gateway of the account the payouts are paid from.</param>
    /// <returns>The event.</returns>
    public static MerchantAccountPayoutsConnectedDomainEvent Create(Guid aggregateId, Guid tenant, string provider, string sourceAccountId)
    {
        return new MerchantAccountPayoutsConnectedDomainEvent(aggregateId, tenant, provider, sourceAccountId);
    }
}
