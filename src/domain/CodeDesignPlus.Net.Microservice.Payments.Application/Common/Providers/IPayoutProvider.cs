using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// Pays third parties out of the merchant account.
/// </summary>
/// <remarks>
/// Each payout goes alone in its own batch. Requesting it is not paying it: the provider confirms it later by event,
/// and it may wait for an approver of the tenant on the provider's panel.
/// </remarks>
public interface IPayoutProvider : IPaymentProvider
{
    /// <summary>
    /// Sends a payout to the provider.
    /// </summary>
    /// <param name="order">What to pay and to whom.</param>
    /// <param name="credentials">The merchant account that pays; it must have payouts connected.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ids the provider gave it and its status.</returns>
    Task<PayoutSubmission> SubmitAsync(PayoutOrder order, MerchantCredentials credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The state of a payout at the gateway, read from its API: the status, the transaction, what it charged and when it
    /// applied it. Events only say that something changed; this is what this service trusts.
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="batchId">The id of the batch at the gateway.</param>
    /// <param name="currency">ISO 4217 currency of the payout: the gateway's amounts are read in it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The state, normalized.</returns>
    Task<ProviderPayoutState> GetPayoutStateAsync(MerchantCredentials credentials, string batchId, string currency, CancellationToken cancellationToken);

    /// <summary>
    /// What the daily limit of payouts still allows today, when the gateway has one.
    /// </summary>
    /// <param name="credentials">The merchant account that pays.</param>
    /// <param name="currency">ISO 4217 currency of the answer: the tenant's.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The available amount, or null when the gateway does not tell it.</returns>
    Task<Money?> GetDailyAvailableAsync(MerchantCredentials credentials, string currency, CancellationToken cancellationToken);

    /// <summary>
    /// Banks the provider can pay to.
    /// </summary>
    /// <param name="credentials">The merchant account that pays; it must have payouts connected.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The banks, with the id the provider expects in a payout and their clearing code in the country.</returns>
    Task<IReadOnlyList<PayoutBank>> GetBanksAsync(MerchantCredentials credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The accounts the gateway can pay third parties from, asked with the payouts credentials in the environment of the
    /// collection account. It is also how those credentials are validated: they have no format that tells their
    /// environment, only the API that answers to them does.
    /// </summary>
    /// <param name="environment">The environment of the collection account.</param>
    /// <param name="credentials">The payouts credentials in clear.</param>
    /// <param name="currency">ISO 4217 currency the balances are expressed in: the tenant's.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The source accounts.</returns>
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">Thrown when the gateway rejects the credentials, telling apart those of the other environment.</exception>
    Task<IReadOnlyList<PayoutSourceAccountOption>> GetSourceAccountsAsync(MerchantAccountEnvironment environment, CredentialValues credentials, string currency, CancellationToken cancellationToken);

    /// <summary>
    /// Reads an event the gateway posted to the payouts webhook, without trusting it yet.
    /// </summary>
    /// <param name="body">The raw body of the request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What the event claims, or null when it is not a payouts event this adapter knows.</returns>
    Task<ProviderPayoutNotification?> ReadPayoutNotificationAsync(string body, CancellationToken cancellationToken);

    /// <summary>
    /// Checks the signature of a payouts event against the payouts events secret of the account it refers to.
    /// </summary>
    /// <param name="body">The raw body of the request.</param>
    /// <param name="checksumHeader">The checksum the gateway sent in a header, when it sends one.</param>
    /// <param name="credentials">The merchant account the event refers to.</param>
    /// <returns>Whether the event was signed by that merchant.</returns>
    bool IsAuthenticPayoutEvent(string body, string? checksumHeader, MerchantCredentials credentials);
}

/// <summary>
/// An account the gateway can pay third parties from, as it lists it.
/// </summary>
/// <param name="Id">Id of the account at the gateway.</param>
/// <param name="Kind">Whether it is the gateway's own balance or a bank account.</param>
/// <param name="AccountType">Type of the bank account, as the gateway names it; none for the gateway's own balance.</param>
/// <param name="BankName">Bank of the account, when it is a bank account.</param>
/// <param name="MaskedNumber">The last four characters of the number behind a mask (<see cref="PayoutsSourceAccount.MaskNumber"/>); never the whole number.</param>
/// <param name="Status">Whether the gateway can pay from it.</param>
/// <param name="Balance">Its available balance, when the gateway says it.</param>
/// <param name="IsSuggested">Whether it is the one to offer first: the gateway's own balance, where the collected money is.</param>
public sealed record PayoutSourceAccountOption(string Id, PayoutsSourceAccountKind Kind, string? AccountType, string? BankName, string? MaskedNumber, PayoutSourceAccountStatus Status, Money? Balance, bool IsSuggested);

/// <summary>
/// Whether a gateway can pay third parties from an account, whatever the gateway calls its states.
/// </summary>
public enum PayoutSourceAccountStatus
{
    /// <summary>
    /// The gateway did not say, or said something this service does not know.
    /// </summary>
    Unknown = 0,
    /// <summary>
    /// The gateway can pay from it.
    /// </summary>
    Active = 1,
    /// <summary>
    /// The gateway cannot pay from it until the merchant activates it at the gateway.
    /// </summary>
    Inactive = 2
}

/// <summary>
/// A payouts event as the gateway posted it, before its signature is checked.
/// </summary>
/// <param name="Event">The kind of event, as the gateway names it (for example <c>payout.updated</c>).</param>
/// <param name="Reference">The reference of the batch, which is the id of the payout in this service, when the event carries it.</param>
/// <param name="BatchId">Id of the batch at the gateway, when the event carries it.</param>
/// <param name="TransactionId">Id of the transaction at the gateway, when the event is about one.</param>
/// <param name="Status">The status the event reports, as the gateway names it.</param>
public sealed record ProviderPayoutNotification(string Event, string? Reference, string? BatchId, string? TransactionId, string? Status);

/// <summary>
/// A payout as the provider needs it.
/// </summary>
/// <param name="PayoutId">Id of the payout; it is the idempotency key and the reference of the batch.</param>
/// <param name="Amount">Amount to pay.</param>
/// <param name="Beneficiary">Bank account that receives it. Lives only in memory while the payout is sent.</param>
public sealed record PayoutOrder(Guid PayoutId, Money Amount, PayoutBeneficiaryAccount Beneficiary);

/// <summary>
/// Bank account of a beneficiary, as the provider needs it.
/// </summary>
/// <param name="LegalIdType">Type of the holder's document, in the provider's code.</param>
/// <param name="LegalId">Number of the holder's document.</param>
/// <param name="BankId">Bank, in the provider's code.</param>
/// <param name="AccountType">Savings or checking; the adapter writes it in the provider's code.</param>
/// <param name="AccountNumber">Account number.</param>
/// <param name="IsLegalEntity">Whether the holder is a company and not a natural person.</param>
/// <param name="Name">Holder of the account.</param>
/// <param name="Email">Where the provider notifies the beneficiary; optional.</param>
public sealed record PayoutBeneficiaryAccount(string LegalIdType, string LegalId, string BankId, AccountType AccountType, string AccountNumber, string Name, bool IsLegalEntity, string? Email)
{
    /// <summary>
    /// Never prints the account number.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(PayoutBeneficiaryAccount)} {{ BankId = {BankId}, AccountType = {AccountType} }}";
}

/// <summary>
/// What the provider answered when it received a payout: the batch it created, or why it refused to create it.
/// </summary>
/// <remarks>
/// A refusal is an answer, not a failure of the call: the request was read and will not succeed as it is. What may succeed
/// on a retry (the gateway down, a timeout) is thrown instead.
/// </remarks>
/// <param name="BatchId">Id of the provider's batch; null when it refused it.</param>
/// <param name="RejectionReason">Why the provider refused it; null when it created the batch.</param>
public sealed record PayoutSubmission(string? BatchId, string? RejectionReason)
{
    /// <summary>
    /// Whether the provider created the batch.
    /// </summary>
    public bool Accepted => !string.IsNullOrWhiteSpace(BatchId);
}

/// <summary>
/// A bank the provider can pay to.
/// </summary>
/// <param name="Id">Id the provider expects in a payout.</param>
/// <param name="Name">Name of the bank.</param>
/// <param name="ClearingCode">The clearing code of the bank in its country (in Colombia, the ACH code): how a beneficiary,
/// which stores the code of the catalog of banks, is matched to the provider's id (pendings/809). Null when the provider
/// does not tell it, and then the bank cannot be matched.</param>
public sealed record PayoutBank(string Id, string Name, string? ClearingCode);
