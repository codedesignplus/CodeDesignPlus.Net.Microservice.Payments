using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;

/// <summary>
/// Validates the credentials a tenant pastes and seals their secrets with the Vault.
/// </summary>
public interface IMerchantAccountConnector
{
    /// <summary>
    /// Validates the collection credentials of a gateway, against its declaration and against the gateway, and seals the
    /// secret ones, bound to the tenant of the account.
    /// </summary>
    /// <param name="account">The account the credentials are for.</param>
    /// <param name="gateway">Code of the gateway the tenant chose; it must be offered in the tenant's country.</param>
    /// <param name="credentials">The credentials the tenant pasted, by key.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What the account keeps of the credentials.</returns>
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">Thrown when the gateway is not offered, a credential is wrong or the gateway rejects them.</exception>
    Task<MerchantConnection> ValidateCollectAsync(MerchantAccountAggregate account, string gateway, IReadOnlyDictionary<string, string>? credentials, CancellationToken cancellationToken);

    /// <summary>
    /// The accounts the gateway of a connected account can pay third parties from, asked with the payouts credentials the
    /// tenant pasted. It validates them in passing.
    /// </summary>
    /// <param name="account">The connected account.</param>
    /// <param name="credentials">The payouts credentials, by key.</param>
    /// <param name="currency">ISO 4217 currency the balances are expressed in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The source accounts.</returns>
    Task<IReadOnlyList<PayoutSourceAccountOption>> ListSourceAccountsAsync(MerchantAccountAggregate account, IReadOnlyDictionary<string, string>? credentials, string currency, CancellationToken cancellationToken);

    /// <summary>
    /// Validates the payouts credentials in the environment of the account and seals the secret ones.
    /// </summary>
    /// <param name="account">The connected account.</param>
    /// <param name="credentials">The payouts credentials, by key.</param>
    /// <param name="sourceAccountId">The account the payouts are paid from, one of the ones the gateway lists.</param>
    /// <param name="currency">ISO 4217 currency of the tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>What the account keeps of the payouts.</returns>
    Task<PayoutsConnection> ValidatePayoutsAsync(MerchantAccountAggregate account, IReadOnlyDictionary<string, string>? credentials, string sourceAccountId, string currency, CancellationToken cancellationToken);
}

/// <summary>
/// Validates the credentials before anything is stored: a tenant that pastes the wrong ones keeps the ones that worked.
/// </summary>
public sealed class MerchantAccountConnector(IPaymentProviderFactory providers, IPaymentGatewayCountryRepository catalog, IMerchantSecretCipher cipher, ILogger<MerchantAccountConnector> logger) : IMerchantAccountConnector
{
    /// <inheritdoc/>
    public async Task<MerchantConnection> ValidateCollectAsync(MerchantAccountAggregate account, string gateway, IReadOnlyDictionary<string, string>? credentials, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var adapter = providers.FindGateway(gateway);

        ApplicationGuard.IsNull(adapter, Errors.PaymentProviderNotSupported);

        var code = adapter!.Code;
        var offered = await catalog.GetOfferedByCountryAsync(account.Country, cancellationToken);

        ApplicationGuard.IsFalse(offered.Exists(x => string.Equals(x.Gateway, code, StringComparison.OrdinalIgnoreCase)), Errors.PaymentGatewayIsNotOffered.With(code));

        var validated = GatewayCredentialsValidator.Validate(adapter, GatewayCredentialGroup.Collect, credentials);

        var validation = await providers.GetCredentials(code).ValidateAsync(validated.Values, cancellationToken);

        if (!validation.IsValid)
        {
            logger.LogWarning("The keys of the collection account of tenant {Tenant} were rejected by {Provider}: {Reason}", account.Tenant, code, validation.Reason?.Code);
        }

        ApplicationGuard.IsFalse(validation.IsValid, Errors.MerchantKeysWereRejected);

        // The account takes the environment of its credentials (pendings/660): test and live accounts live side by side in
        // one deployment, and every call for the account goes to the API of that environment.
        var environment = validation.Environment ?? validated.Environment;

        ApplicationGuard.IsNull(environment, Errors.MerchantKeysWereRejected);

        var stored = await StoreAsync(account.Tenant, adapter, GatewayCredentialGroup.Collect, validated.Values, cancellationToken);

        return new MerchantConnection(code, environment!.Value, validation.MerchantName, stored);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PayoutSourceAccountOption>> ListSourceAccountsAsync(MerchantAccountAggregate account, IReadOnlyDictionary<string, string>? credentials, string currency, CancellationToken cancellationToken)
    {
        var (_, _, options) = await AskSourceAccountsAsync(account, credentials, currency, cancellationToken);

        return options;
    }

    /// <inheritdoc/>
    public async Task<PayoutsConnection> ValidatePayoutsAsync(MerchantAccountAggregate account, IReadOnlyDictionary<string, string>? credentials, string sourceAccountId, string currency, CancellationToken cancellationToken)
    {
        var (adapter, values, options) = await AskSourceAccountsAsync(account, credentials, currency, cancellationToken);

        var chosen = options.FirstOrDefault(x => string.Equals(x.Id, sourceAccountId?.Trim(), StringComparison.Ordinal));

        ApplicationGuard.IsNull(chosen, Errors.PayoutsSourceAccountIsNotListed);

        var stored = await StoreAsync(account.Tenant, adapter, GatewayCredentialGroup.Payouts, values, cancellationToken);

        return new PayoutsConnection(stored, PayoutsSourceAccount.Create(chosen!.Id, chosen.Kind, chosen.AccountType, chosen.BankName, chosen.MaskedNumber));
    }

    private async Task<(IPaymentGateway Adapter, CredentialValues Values, IReadOnlyList<PayoutSourceAccountOption> Options)> AskSourceAccountsAsync(MerchantAccountAggregate account, IReadOnlyDictionary<string, string>? credentials, string currency, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        ApplicationGuard.IsTrue(account.Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid) || account.Environment is null, Domain.Errors.MerchantAccountIsNotConnected);

        var adapter = providers.FindGateway(account.Provider);

        ApplicationGuard.IsNull(adapter, Errors.PaymentProviderNotSupported);

        // Fails when the gateway cannot pay third parties, before asking it anything.
        var payouts = providers.GetPayouts(adapter!.Code);

        var validated = GatewayCredentialsValidator.Validate(adapter, GatewayCredentialGroup.Payouts, credentials);

        // The payouts credentials tell no environment by their format: only the API of the account's environment answering
        // to them does, and the adapter tells apart the ones of the other environment.
        var options = await payouts.GetSourceAccountsAsync(account.Environment!.Value, validated.Values, currency, cancellationToken);

        return (adapter, validated.Values, options);
    }

    private async Task<StoredCredentials> StoreAsync(Guid tenant, IPaymentGateway adapter, GatewayCredentialGroup group, CredentialValues values, CancellationToken cancellationToken)
    {
        var declared = adapter.Declaration.Of(group);

        var clear = declared.Where(x => !x.IsSecret).ToDictionary(x => x.Key, x => values.Find(x.Key)!, StringComparer.Ordinal);
        var secrets = declared.Where(x => x.IsSecret).ToDictionary(x => x.Key, x => values.Find(x.Key)!, StringComparer.Ordinal);

        var sealedSecrets = secrets.Count == 0 ? [] : await cipher.SealAsync(tenant, secrets, cancellationToken);
        var hints = secrets.ToDictionary(x => x.Key, x => CredentialValues.HintOf(x.Value), StringComparer.Ordinal);

        return StoredCredentials.Create(clear, sealedSecrets, hints);
    }
}
