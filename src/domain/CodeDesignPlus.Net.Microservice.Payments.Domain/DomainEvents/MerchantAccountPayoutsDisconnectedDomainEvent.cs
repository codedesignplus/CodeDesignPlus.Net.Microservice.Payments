namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// A tenant disconnected the payouts of its collection account: it keeps collecting, and its third parties are paid from
/// the bank again.
/// </summary>
[EventKey<MerchantAccountAggregate>(1, "MerchantAccountPayoutsDisconnectedDomainEvent")]
public class MerchantAccountPayoutsDisconnectedDomainEvent(
    Guid aggregateId,
    Guid tenant,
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
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The account.</param>
    /// <param name="tenant">The tenant that owns it.</param>
    /// <returns>The event.</returns>
    public static MerchantAccountPayoutsDisconnectedDomainEvent Create(Guid aggregateId, Guid tenant)
    {
        return new MerchantAccountPayoutsDisconnectedDomainEvent(aggregateId, tenant);
    }
}
