using CodeDesignPlus.Net.Core.Abstractions.Snapshots;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// The current state of a tenant's collection account, for a copy that was born after the account existed or that missed an
/// event (Kappali pendings/340). Carries no credential.
/// </summary>
/// <remarks>
/// The SDK publishes it only when a copy asks for it at start-up, addressed to that copy; it does not go out with each change.
/// </remarks>
/// <param name="aggregateId">The account.</param>
/// <param name="tenant">The tenant that owns it.</param>
/// <param name="provider">Code of its gateway; null while it has none connected.</param>
/// <param name="status">The state of the account.</param>
/// <param name="payoutsConnected">Whether the payouts to third parties are connected.</param>
/// <param name="eventId">The id of the event (optional).</param>
/// <param name="occurredAt">When it was read (optional).</param>
/// <param name="metadata">Additional metadata (optional).</param>
[EventKey<MerchantAccountAggregate>(1, "MerchantAccountSnapshotDomainEvent")]
public class MerchantAccountSnapshotDomainEvent(
    Guid aggregateId,
    Guid tenant,
    string? provider,
    MerchantAccountStatus status,
    bool payoutsConnected,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : SnapshotDomainEvent(aggregateId, tenant, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Code of the gateway of the account; null while it has none connected.
    /// </summary>
    public string? Provider { get; } = provider;

    /// <summary>
    /// The state of the account.
    /// </summary>
    public MerchantAccountStatus Status { get; } = status;

    /// <summary>
    /// Whether the payouts to third parties are connected, as announced by <see cref="MerchantAccountPayoutsConnectedDomainEvent"/>
    /// and <see cref="MerchantAccountPayoutsDisconnectedDomainEvent"/>. An account whose keys the gateway rejects keeps them
    /// connected: <see cref="Status"/> says it.
    /// </summary>
    public bool PayoutsConnected { get; } = payoutsConnected;
}
