using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

/// <summary>
/// The tenant's collection account ready to pay third parties: the account, its credentials in clear and the adapter of
/// its gateway.
/// </summary>
/// <param name="Account">The collection account.</param>
/// <param name="Credentials">Its credentials, opened for this operation only.</param>
/// <param name="Gateway">The adapter of its gateway.</param>
public sealed record PayoutConnection(MerchantAccountAggregate Account, MerchantCredentials Credentials, IPayoutProvider Gateway);

/// <summary>
/// Finds the collection account that pays third parties for a tenant.
/// </summary>
public interface IPayoutConnections
{
    /// <summary>
    /// The connection of a tenant, or null when its account is not active, has no payments to third parties connected or
    /// its gateway cannot pay them.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The connection, or null.</returns>
    Task<PayoutConnection?> FindAsync(Guid tenant, CancellationToken cancellationToken);
}

/// <summary>
/// Finds the collection account that pays third parties for a tenant.
/// </summary>
public sealed class PayoutConnections(IMerchantAccountRepository accounts, IMerchantCredentialsResolver credentialsResolver, IPaymentProviderFactory providers) : IPayoutConnections
{
    /// <inheritdoc/>
    public async Task<PayoutConnection?> FindAsync(Guid tenant, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByTenantAsync(tenant, cancellationToken);

        if (account is null || !account.PayoutsEnabled || !providers.CapabilitiesOf(account.Provider).Contains(PaymentGatewayCapability.Payouts))
        {
            return null;
        }

        var credentials = await credentialsResolver.ForAccountAsync(account, cancellationToken);

        if (credentials is null || string.IsNullOrWhiteSpace(credentials.PayoutsSourceAccountId))
        {
            return null;
        }

        return new PayoutConnection(account, credentials, providers.GetPayouts(credentials.Provider));
    }
}
