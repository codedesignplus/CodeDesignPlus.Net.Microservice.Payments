using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// Tells which settlements the provider paid out of a merchant account to its bank account, and what each one carried
/// (Kappali pendings/755). Not every provider can; one that cannot simply does not implement it.
/// </summary>
/// <remarks>
/// Asked in three steps so that the run only reaches the provider for what it needs: the settlements of a period, the
/// transactions of one paid settlement, and the breakdown of the transactions that are payments of this service.
/// </remarks>
public interface ISettlementProvider : IPaymentProvider
{
    /// <summary>
    /// The settlements of a merchant account created in a period, paid or not.
    /// </summary>
    /// <param name="credentials">The merchant account.</param>
    /// <param name="from">Start of the period.</param>
    /// <param name="until">End of the period.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The settlements.</returns>
    Task<IReadOnlyList<ProviderSettlement>> GetSettlementsAsync(MerchantCredentials credentials, Instant from, Instant until, CancellationToken cancellationToken);

    /// <summary>
    /// The transactions a settlement paid out, every one the merchant collected, and the whole transfer in their currency.
    /// </summary>
    /// <param name="credentials">The merchant account.</param>
    /// <param name="settlement">The settlement.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transfer and its transactions, or null when none of its transactions could be found.</returns>
    Task<ProviderSettlementContent?> GetContentAsync(MerchantCredentials credentials, ProviderSettlement settlement, CancellationToken cancellationToken);

    /// <summary>
    /// What the provider kept of a transaction and what it paid out of it.
    /// </summary>
    /// <param name="credentials">The merchant account.</param>
    /// <param name="transactionId">Id of the transaction at the provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The breakdown.</returns>
    Task<ProviderTransactionBreakdown> GetBreakdownAsync(MerchantCredentials credentials, string transactionId, CancellationToken cancellationToken);
}

/// <summary>
/// A settlement as the provider lists it.
/// </summary>
/// <param name="Id">Id of the settlement at the provider.</param>
/// <param name="IsPaid">Whether the provider already transferred it; only a paid settlement is recorded.</param>
/// <param name="CreatedAt">When the provider created it.</param>
/// <param name="PaidAt">When it was paid out; meaningful only when <paramref name="IsPaid"/>.</param>
/// <param name="BankAccountType">Type of the receiving bank account, as the provider names it.</param>
/// <param name="BankAccountLast4">Last four digits of the receiving bank account; the adapter never passes the whole number on.</param>
public sealed record ProviderSettlement(string Id, bool IsPaid, Instant CreatedAt, Instant PaidAt, string? BankAccountType, string? BankAccountLast4);

/// <summary>
/// What a settlement transferred.
/// </summary>
/// <param name="Amount">The whole transfer.</param>
/// <param name="Transactions">Every transaction it paid out.</param>
public sealed record ProviderSettlementContent(Money Amount, IReadOnlyList<ProviderSettledTransaction> Transactions);

/// <summary>
/// A transaction a settlement paid out.
/// </summary>
/// <param name="TransactionId">Id of the transaction at the provider.</param>
/// <param name="Reference">The reference it was charged with: the id of the payment when this service charged it.</param>
public sealed record ProviderSettledTransaction(string TransactionId, string? Reference);

/// <summary>
/// What the provider kept of a transaction and what it paid out of it.
/// </summary>
/// <param name="Gross">What the payer paid.</param>
/// <param name="Fee">The commission, without its tax.</param>
/// <param name="FeeTax">The tax on the commission.</param>
/// <param name="Net">What the provider paid out of it.</param>
public sealed record ProviderTransactionBreakdown(Money Gross, Money Fee, Money FeeTax, Money Net);
