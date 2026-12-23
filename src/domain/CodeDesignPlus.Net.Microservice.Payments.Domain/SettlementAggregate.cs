using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain;

/// <summary>
/// A settlement the provider paid out of a tenant's merchant account: one transfer that groups the net of one or more collected
/// payments (Kappali pendings/755). It reaches the tenant's bank account or, when the tenant pays out of the gateway's own
/// wallet, only moves the money into that wallet (<see cref="Destination"/>).
/// </summary>
/// <remarks>
/// <para>
/// It is the record that the settlement was seen and announced: its id derives from the tenant, the provider and the
/// provider's id of the settlement, so a run that finds it again does nothing (<see cref="IdFor"/>). Only paid settlements
/// are recorded; one still in process is looked up again on the next run.
/// </para>
/// <para>
/// It lists only the payments of this service that belong to the tenant: a merchant can also receive payments that were
/// not charged through this service (a payment link, or the platform's own sales), and those are not the tenant's books.
/// <see cref="Amount"/> is still the whole transfer the provider reported, so the difference with the payments is visible.
/// </para>
/// <para>
/// Written once, by the settlement run, which does not run twice at a time; it is never updated, so it is not versioned.
/// </para>
/// </remarks>
public class SettlementAggregate(Guid id) : AggregateRootBase(id)
{
    /// <summary>
    /// Namespace of the ids derived from the settlement. Changing it would announce every stored settlement again.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("2f8d6c41-7a5e-4b93-8e10-755c0d3a9b17");

    /// <summary>
    /// Tenant whose merchant account was paid out.
    /// </summary>
    public Guid Tenant { get; private set; }

    /// <summary>
    /// Code of the provider that paid it out.
    /// </summary>
    public string Provider { get; private set; } = null!;

    /// <summary>
    /// Id of the settlement at the provider.
    /// </summary>
    public string ProviderSettlementId { get; private set; } = null!;

    /// <summary>
    /// When the provider paid it out.
    /// </summary>
    public Instant PaidAt { get; private set; }

    /// <summary>
    /// The whole transfer, as the provider reported it.
    /// </summary>
    public Money Amount { get; private set; } = null!;

    /// <summary>
    /// Type of the bank account that received it, as the provider names it (for example <c>SAVINGS</c>); null when it did not say.
    /// </summary>
    public string? BankAccountType { get; private set; }

    /// <summary>
    /// Last four digits of the bank account that received it; never the whole number.
    /// </summary>
    public string? BankAccountLast4 { get; private set; }

    /// <summary>
    /// The payments of this service it paid out.
    /// </summary>
    public List<SettledPayment> Payments { get; private set; } = [];

    /// <summary>
    /// Where the money went. Null in the settlements recorded before it existed, which all went to the bank: they were announced.
    /// </summary>
    /// <remarks>
    /// Not in the constructor (rule 31): the stored settlements do not have it.
    /// </remarks>
    public SettlementDestination? Destination { get; private set; }

    /// <summary>
    /// The id of a settlement: always the same for the same tenant, provider and settlement.
    /// </summary>
    /// <param name="tenant">The tenant whose account was paid out.</param>
    /// <param name="provider">The provider's code.</param>
    /// <param name="providerSettlementId">The provider's id of the settlement.</param>
    /// <returns>The deterministic id.</returns>
    public static Guid IdFor(Guid tenant, string provider, string providerSettlementId) => DeterministicGuid.Create(IdNamespace, $"{tenant}|{provider.ToUpperInvariant()}|{providerSettlementId}");

    /// <summary>
    /// Records a settlement the provider paid out and announces it.
    /// </summary>
    /// <param name="tenant">The tenant whose account was paid out.</param>
    /// <param name="provider">The provider's code.</param>
    /// <param name="providerSettlementId">The provider's id of the settlement.</param>
    /// <param name="paidAt">When the provider paid it out.</param>
    /// <param name="amount">The whole transfer.</param>
    /// <param name="bankAccountType">Type of the receiving bank account, when known.</param>
    /// <param name="bankAccountLast4">Last four digits of the receiving bank account, when known.</param>
    /// <param name="payments">The payments of this service it paid out; at least one.</param>
    /// <returns>The settlement, with its <see cref="SettlementPaidOutDomainEvent"/>.</returns>
    public static SettlementAggregate RecordPaidOut(Guid tenant, string provider, string providerSettlementId, Instant paidAt, Money amount, string? bankAccountType, string? bankAccountLast4, IReadOnlyList<SettledPayment> payments)
    {
        var aggregate = Build(tenant, provider, providerSettlementId, paidAt, amount, bankAccountType, bankAccountLast4, payments, SettlementDestination.BankAccount);

        aggregate.AddEvent(SettlementPaidOutDomainEvent.Create(aggregate.Id, tenant, provider, providerSettlementId, paidAt, amount, aggregate.BankAccountType, aggregate.BankAccountLast4, aggregate.Payments));

        return aggregate;
    }

    /// <summary>
    /// Records a settlement that only moved the collected money into the gateway's own wallet of the tenant, the one its payouts
    /// leave from. It is not announced: the money never left the gateway, so it is not a transfer to the bank (Kappali
    /// pendings/660, B3.0).
    /// </summary>
    /// <remarks>
    /// With Wompi and the automatic settlement turned off, the listing of settlements names the bank account all the same
    /// (settlement 4245594 of 22-dec-2026, «account ending in 6062»), while the money stayed in the Wompi Cuenta and paid a
    /// supplier from there.
    /// </remarks>
    /// <param name="tenant">The tenant whose account was paid out.</param>
    /// <param name="provider">The provider's code.</param>
    /// <param name="providerSettlementId">The provider's id of the settlement.</param>
    /// <param name="paidAt">When the provider paid it out.</param>
    /// <param name="amount">The whole transfer.</param>
    /// <param name="bankAccountType">Type of the bank account the provider named, when known.</param>
    /// <param name="bankAccountLast4">Last four digits of the bank account the provider named, when known.</param>
    /// <param name="payments">The payments of this service it carried; at least one.</param>
    /// <returns>The settlement, without events.</returns>
    public static SettlementAggregate RecordKeptInGatewayWallet(Guid tenant, string provider, string providerSettlementId, Instant paidAt, Money amount, string? bankAccountType, string? bankAccountLast4, IReadOnlyList<SettledPayment> payments)
    {
        return Build(tenant, provider, providerSettlementId, paidAt, amount, bankAccountType, bankAccountLast4, payments, SettlementDestination.GatewayWallet);
    }

    private static SettlementAggregate Build(Guid tenant, string provider, string providerSettlementId, Instant paidAt, Money amount, string? bankAccountType, string? bankAccountLast4, IReadOnlyList<SettledPayment> payments, SettlementDestination destination)
    {
        DomainGuard.GuidIsEmpty(tenant, Errors.MerchantAccountTenantCannotBeEmpty);
        DomainGuard.IsNullOrEmpty(provider, Errors.SettlementProviderIsRequired);
        DomainGuard.IsNullOrEmpty(providerSettlementId, Errors.SettlementProviderIdIsRequired);
        DomainGuard.IsNull(amount, Errors.AmountCannotBeNull);
        DomainGuard.IsTrue(payments is null || payments.Count == 0, Errors.SettlementWithoutPayments);

        var id = IdFor(tenant, provider, providerSettlementId);

        var aggregate = new SettlementAggregate(id)
        {
            Tenant = tenant,
            Provider = provider,
            ProviderSettlementId = providerSettlementId,
            PaidAt = paidAt,
            Amount = amount,
            BankAccountType = string.IsNullOrWhiteSpace(bankAccountType) ? null : bankAccountType,
            BankAccountLast4 = string.IsNullOrWhiteSpace(bankAccountLast4) ? null : bankAccountLast4,
            Payments = [.. payments!],
            Destination = destination,
            IsActive = true,
            CreatedBy = CodeDesignPlus.Net.Core.Abstractions.Users.SystemUser.Id,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        return aggregate;
    }
}
