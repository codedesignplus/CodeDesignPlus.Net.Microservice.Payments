using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// The gateway did not pay the beneficiary, or the payout was never approved: the amount did not leave the account.
/// </summary>
/// <remarks>
/// When the gateway charged its tariff anyway, <see cref="Charges"/> says how much, exactly as it reported it: that is the
/// only money that left the account.
/// </remarks>
[EventKey<PayoutAggregate>(1, "PayoutFailedDomainEvent")]
public class PayoutFailedDomainEvent(
    Guid aggregateId,
    Guid tenant,
    string module,
    Guid referenceId,
    PayoutPurpose purpose,
    string? provider,
    string? providerTransactionId,
    Money amount,
    string? failureReason,
    PayoutCharges? charges,
    Instant failedAt,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant whose collection account was to pay.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Module that asked for the payout.
    /// </summary>
    public string Module { get; } = module;

    /// <summary>
    /// Id of what was to be paid in that module.
    /// </summary>
    public Guid ReferenceId { get; } = referenceId;

    /// <summary>
    /// Why the money was to leave the account.
    /// </summary>
    public PayoutPurpose Purpose { get; } = purpose;

    /// <summary>
    /// Code of the gateway, when the payout reached it.
    /// </summary>
    public string? Provider { get; } = provider;

    /// <summary>
    /// Id of the transaction at the gateway, when it had one.
    /// </summary>
    public string? ProviderTransactionId { get; } = providerTransactionId;

    /// <summary>
    /// What was to reach the beneficiary.
    /// </summary>
    public Money Amount { get; } = amount;

    /// <summary>
    /// Why it failed, as the gateway said it.
    /// </summary>
    public string? FailureReason { get; } = failureReason;

    /// <summary>
    /// What the gateway charged even so, when it charged anything.
    /// </summary>
    public PayoutCharges? Charges { get; } = charges;

    /// <summary>
    /// When the failure was known.
    /// </summary>
    public Instant FailedAt { get; } = failedAt;

    /// <summary>
    /// Builds the event.
    /// </summary>
    /// <returns>The event.</returns>
    public static PayoutFailedDomainEvent Create(Guid aggregateId, Guid tenant, string module, Guid referenceId, PayoutPurpose purpose, string? provider, string? providerTransactionId, Money amount, string? failureReason, PayoutCharges? charges, Instant failedAt)
        => new(aggregateId, tenant, module, referenceId, purpose, provider, providerTransactionId, amount, failureReason, charges, failedAt);
}
