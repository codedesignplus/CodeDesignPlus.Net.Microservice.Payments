using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

/// <summary>
/// Why a payout cannot be paid now. The numbers are the ones of <c>PayoutRejection</c> in <c>payment.proto</c>.
/// </summary>
/// <remarks>
/// A closed list: each value is a branch the caller takes (connect, register the beneficiary, top up, wait for tomorrow),
/// so a new one needs code on both sides (rule 27).
/// </remarks>
public enum PayoutRejection
{
    /// <summary>
    /// The gateway can pay it.
    /// </summary>
    None = 0,
    /// <summary>
    /// The account does not pay third parties: not active, payouts not connected or a gateway without them.
    /// </summary>
    PayoutsNotConnected = 1,
    /// <summary>
    /// The beneficiary does not exist in the tenant, is inactive or the gateway does not pay to its bank.
    /// </summary>
    BeneficiaryNotFound = 2,
    /// <summary>
    /// Below the smallest payout the gateway accepts.
    /// </summary>
    BelowMinimum = 3,
    /// <summary>
    /// The source account at the gateway does not have the total.
    /// </summary>
    InsufficientGatewayBalance = 4,
    /// <summary>
    /// The daily limit of the gateway does not allow it today.
    /// </summary>
    DailyLimitExceeded = 5,
    /// <summary>
    /// The request is not valid as it is.
    /// </summary>
    InvalidRequest = 6
}

/// <summary>
/// What a payout would cost and whether the gateway can pay it now.
/// </summary>
/// <param name="Provider">Code of the gateway; null when there is none connected.</param>
/// <param name="Amount">What reaches the beneficiary.</param>
/// <param name="Fee">Estimated tariff, without its tax.</param>
/// <param name="FeeTax">Estimated tax on the tariff.</param>
/// <param name="TransactionTax">Estimated tax on the movement.</param>
/// <param name="Total">Everything that would leave the source account.</param>
/// <param name="SourceBalance">Balance of the source account at the gateway, when it tells it.</param>
/// <param name="DailyAvailable">What the daily limit still allows, when it tells it.</param>
/// <param name="Rejection">Why it cannot be paid now; <see cref="PayoutRejection.None"/> when it can.</param>
/// <param name="Error">The error that explains the rejection.</param>
public sealed record PayoutQuote(string? Provider, Money Amount, Money Fee, Money FeeTax, Money TransactionTax, Money Total, Money? SourceBalance, Money? DailyAvailable, PayoutRejection Rejection, Error? Error)
{
    /// <summary>
    /// The net of the tenant's collections the gateway captured and has not yet moved into the source account, when it was
    /// asked for and the settlements could be read (Kappali pendings/660).
    /// </summary>
    public Money? CollectionsInTransit { get; init; }

    /// <summary>
    /// A quote that stops before the prices: nothing to estimate.
    /// </summary>
    /// <param name="amount">What was to reach the beneficiary.</param>
    /// <param name="rejection">Why.</param>
    /// <param name="error">The error that explains it.</param>
    /// <param name="provider">The gateway, when known.</param>
    /// <returns>The rejected quote.</returns>
    public static PayoutQuote Rejected(Money amount, PayoutRejection rejection, Error error, string? provider = null)
    {
        var zero = Money.FromLong(0, amount.Currency);

        return new PayoutQuote(provider, amount, zero, zero, zero, amount, null, null, rejection, error);
    }
}

/// <summary>
/// Quotes a payout of a tenant against the catalog of its gateway and the gateway's live balance and limit.
/// </summary>
public interface IPayoutQuoter
{
    /// <summary>
    /// Quotes a payout. Never creates anything.
    /// </summary>
    /// <param name="tenant">The tenant whose account would pay.</param>
    /// <param name="amount">What reaches the beneficiary.</param>
    /// <param name="beneficiaryId">The beneficiary, when known.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The quote, with its rejection when the gateway cannot pay it now.</returns>
    Task<PayoutQuote> QuoteAsync(Guid tenant, Money amount, Guid? beneficiaryId, CancellationToken cancellationToken);

    /// <summary>
    /// Quotes a payout with a connection already open.
    /// </summary>
    /// <param name="connection">The tenant's connection.</param>
    /// <param name="amount">What reaches the beneficiary.</param>
    /// <param name="beneficiary">The beneficiary, when known.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The quote.</returns>
    Task<PayoutQuote> QuoteAsync(PayoutConnection connection, Money amount, BeneficiaryAggregate? beneficiary, CancellationToken cancellationToken);
}

/// <summary>
/// Quotes a payout: the tariff of the catalog (fixed + rate + its tax) and the tax on the movement estimate what leaves
/// the account; the gateway says, live, whether the source account and the daily limit cover it.
/// </summary>
/// <remarks>
/// The estimate is only to block beforehand a payout the money does not cover: what the books take is what the gateway
/// reports once it pays (pendings/660, B2.2).
/// </remarks>
public sealed class PayoutQuoter(IPayoutConnections connections, IBeneficiaryRepository beneficiaries, IPaymentGatewayTerms terms, IGatewayBanks gatewayBanks) : IPayoutQuoter
{
    /// <inheritdoc/>
    public async Task<PayoutQuote> QuoteAsync(Guid tenant, Money amount, Guid? beneficiaryId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(amount);

        var connection = await connections.FindAsync(tenant, cancellationToken);

        if (connection is null)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.PayoutsNotConnected, Errors.PayoutsAreNotEnabled);
        }

        BeneficiaryAggregate? beneficiary = null;

        if (beneficiaryId is { } id)
        {
            beneficiary = await beneficiaries.FindAsync<BeneficiaryAggregate>(id, tenant, cancellationToken);

            if (beneficiary is null || beneficiary.Tenant != tenant)
            {
                return PayoutQuote.Rejected(amount, PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryNotFound, connection.Gateway.Code);
            }
        }

        return await QuoteAsync(connection, amount, beneficiary, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PayoutQuote> QuoteAsync(PayoutConnection connection, Money amount, BeneficiaryAggregate? beneficiary, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(amount);

        var provider = connection.Gateway.Code;

        if (amount.Amount <= 0)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.InvalidRequest, Errors.InvalidRequest, provider);
        }

        if (beneficiary is not null && !beneficiary.IsActive)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryCannotReceivePayouts, provider);
        }

        // The beneficiary keeps the clearing code of the catalog; the gateway pays it only if it lists that bank
        // (pendings/809). No new value in the proto: the caller already branches on BeneficiaryNotFound, and the error
        // tells why.
        if (beneficiary is not null && await gatewayBanks.FindAsync(connection, beneficiary.BankCode, cancellationToken) is null)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryBankIsNotPaidByGateway, provider);
        }

        var entry = await terms.FindAsync(provider, connection.Account.Country, amount.Currency, cancellationToken);

        if (entry is null || entry.PayoutFee is null)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.PayoutsNotConnected, Errors.PayoutsAreNotEnabled, provider);
        }

        if (entry.MinimumPayoutAmount is { } minimum && amount.Amount < minimum.Amount)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.BelowMinimum, Errors.PayoutBelowGatewayMinimum, provider);
        }

        var fee = entry.PayoutFee.Apply(amount) ?? new ProviderFee(Money.FromLong(0, amount.Currency), Money.FromLong(0, amount.Currency), ProviderFeeSources.Calculated);
        var debited = Money.FromLong(amount.Amount + fee.Fee.Amount + fee.Tax.Amount, amount.Currency);
        var transactionTax = entry.EstimateTransactionTax(debited);
        var total = Money.FromLong(debited.Amount + transactionTax.Amount, amount.Currency);

        IReadOnlyList<Common.Providers.PayoutSourceAccountOption> sources;

        // Keys the gateway refuses, or keys of the other environment than the collection account, do not pay: that is a
        // rejection the caller shows and acts on (connect them again), not a failure of the quote (Kappali pendings/660).
        try
        {
            sources = await connection.Gateway.GetSourceAccountsAsync(connection.Credentials.Environment, connection.Credentials.Values, amount.Currency, cancellationToken);
        }
        catch (CodeDesignPlusException exception) when (CredentialsErrorOf(exception) is { } credentialsError)
        {
            return PayoutQuote.Rejected(amount, PayoutRejection.PayoutsNotConnected, credentialsError, provider);
        }

        var balance = sources.FirstOrDefault(x => x.Id == connection.Credentials.PayoutsSourceAccountId)?.Balance;
        var daily = await connection.Gateway.GetDailyAvailableAsync(connection.Credentials, amount.Currency, cancellationToken);

        var (rejection, error) = (balance, daily) switch
        {
            ({ } available, _) when available.Amount < total.Amount => (PayoutRejection.InsufficientGatewayBalance, Errors.PayoutGatewayBalanceIsInsufficient),
            (_, { } limit) when limit.Amount < total.Amount => (PayoutRejection.DailyLimitExceeded, Errors.PayoutDailyLimitExceeded),
            _ => (PayoutRejection.None, (Error?)null)
        };

        return new PayoutQuote(provider, amount, fee.Fee, fee.Tax, transactionTax, total, balance, daily, rejection, error);
    }

    private static Error? CredentialsErrorOf(CodeDesignPlusException exception)
    {
        if (exception.Code == Errors.PayoutsCredentialsAreFromOtherEnvironment.Code)
        {
            return Errors.PayoutsCredentialsAreFromOtherEnvironment;
        }

        if (exception.Code == Errors.PayoutsCredentialsWereRejected.Code)
        {
            return Errors.PayoutsCredentialsWereRejected;
        }

        return null;
    }
}
