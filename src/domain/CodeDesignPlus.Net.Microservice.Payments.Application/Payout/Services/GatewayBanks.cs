using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

/// <summary>
/// The banks the gateway of a connection pays to, matched to the catalog of banks by their clearing code (pendings/809).
/// </summary>
public interface IGatewayBanks
{
    /// <summary>
    /// The banks the gateway pays to.
    /// </summary>
    /// <param name="connection">The tenant's connection.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The banks, with the gateway's id and their clearing code.</returns>
    Task<IReadOnlyList<PayoutBank>> ListAsync(PayoutConnection connection, CancellationToken cancellationToken);

    /// <summary>
    /// The gateway's bank of a clearing code of the catalog.
    /// </summary>
    /// <param name="connection">The tenant's connection.</param>
    /// <param name="clearingCode">The clearing code a beneficiary stores.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The gateway's bank, or null when the gateway does not pay to that bank.</returns>
    Task<PayoutBank?> FindAsync(PayoutConnection connection, string clearingCode, CancellationToken cancellationToken);
}

/// <summary>
/// Reads the banks of the gateway and keeps them in the cache for <see cref="PaymentProvidersOptions.PayoutBanksCacheLifetime"/>.
/// </summary>
/// <remarks>
/// The list is the same for every tenant of a gateway and an environment, so the key carries those two and not the tenant.
/// A bank without a clearing code is kept in the list but never matched: matching by name is not reliable.
/// </remarks>
public sealed class GatewayBanks(ICacheManager cache, IOptions<PaymentProvidersOptions> options) : IGatewayBanks
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<PayoutBank>> ListAsync(PayoutConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var key = $"PayoutBanks:{connection.Gateway.Code}:{connection.Credentials.Environment}";

        if (await cache.ExistsAsync(key))
        {
            return await cache.GetAsync<List<PayoutBank>>(key);
        }

        var banks = (await connection.Gateway.GetBanksAsync(connection.Credentials, cancellationToken)).ToList();

        if (banks.Count > 0)
        {
            await cache.SetAsync(key, banks, options.Value.PayoutBanksCacheLifetime);
        }

        return banks;
    }

    /// <inheritdoc/>
    public async Task<PayoutBank?> FindAsync(PayoutConnection connection, string clearingCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clearingCode))
        {
            return null;
        }

        var banks = await ListAsync(connection, cancellationToken);

        return banks.FirstOrDefault(x => string.Equals(x.ClearingCode?.Trim(), clearingCode.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
