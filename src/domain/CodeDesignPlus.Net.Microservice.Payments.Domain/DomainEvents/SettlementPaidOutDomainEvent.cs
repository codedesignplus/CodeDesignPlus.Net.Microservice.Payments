using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

/// <summary>
/// The provider paid out a settlement of a tenant's merchant account to its bank account (Kappali pendings/755).
/// </summary>
/// <remarks>
/// <para>
/// It is the same for every provider: who paid it out (<c>Provider</c>, <c>ProviderSettlementId</c>), when
/// (<c>PaidAt</c>), how much was transferred (<c>Amount</c>, the whole transfer as the provider reported it), where
/// (<c>BankAccountType</c> and the last four digits in <c>BankAccountLast4</c>, never the whole number) and which payments of
/// this service it carried, each with its gross, the commission and its tax the provider kept, and its net.
/// </para>
/// <para>
/// <c>Payments</c> lists only the tenant's payments charged through this service: the transfer may also carry money the
/// merchant collected outside it, so the sum of their nets may be lower than <c>Amount</c>. Published once per settlement.
/// </para>
/// </remarks>
[EventKey<SettlementAggregate>(1, "SettlementPaidOutDomainEvent")]
public class SettlementPaidOutDomainEvent(
    Guid aggregateId,
    Guid tenant,
    string provider,
    string providerSettlementId,
    Instant paidAt,
    Money amount,
    string? bankAccountType,
    string? bankAccountLast4,
    List<SettledPayment> payments,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>
    /// Tenant whose merchant account was paid out.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Code of the provider that paid it out.
    /// </summary>
    public string Provider { get; } = provider;

    /// <summary>
    /// Id of the settlement at the provider.
    /// </summary>
    public string ProviderSettlementId { get; } = providerSettlementId;

    /// <summary>
    /// When the provider paid it out.
    /// </summary>
    public Instant PaidAt { get; } = paidAt;

    /// <summary>
    /// The whole transfer, as the provider reported it.
    /// </summary>
    public Money Amount { get; } = amount;

    /// <summary>
    /// Type of the receiving bank account, as the provider names it; null when it did not say.
    /// </summary>
    public string? BankAccountType { get; } = bankAccountType;

    /// <summary>
    /// Last four digits of the receiving bank account; null when the provider did not say.
    /// </summary>
    public string? BankAccountLast4 { get; } = bankAccountLast4;

    /// <summary>
    /// The tenant's payments of this service that the settlement paid out.
    /// </summary>
    public List<SettledPayment> Payments { get; } = payments;

    /// <summary>
    /// Creates the event.
    /// </summary>
    /// <param name="aggregateId">The settlement.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="provider">The provider's code.</param>
    /// <param name="providerSettlementId">The provider's id of the settlement.</param>
    /// <param name="paidAt">When it was paid out.</param>
    /// <param name="amount">The whole transfer.</param>
    /// <param name="bankAccountType">Type of the receiving bank account.</param>
    /// <param name="bankAccountLast4">Last four digits of the receiving bank account.</param>
    /// <param name="payments">The payments it paid out.</param>
    /// <returns>The event.</returns>
    public static SettlementPaidOutDomainEvent Create(Guid aggregateId, Guid tenant, string provider, string providerSettlementId, Instant paidAt, Money amount, string? bankAccountType, string? bankAccountLast4, List<SettledPayment> payments)
    {
        return new SettlementPaidOutDomainEvent(aggregateId, tenant, provider, providerSettlementId, paidAt, amount, bankAccountType, bankAccountLast4, payments);
    }
}
