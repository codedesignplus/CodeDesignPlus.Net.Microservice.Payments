namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

/// <summary>
/// Collection accounts of the tenants.
/// </summary>
public interface IMerchantAccountRepository : IRepositoryBase
{
    /// <summary>
    /// The account of a tenant, or null when it has none yet.
    /// </summary>
    /// <param name="tenant">The tenant that owns the account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The tenant's account, or null.</returns>
    Task<MerchantAccountAggregate?> GetByTenantAsync(Guid tenant, CancellationToken cancellationToken);

    /// <summary>
    /// The connected accounts of every tenant, the ones the provider pays out (Kappali pendings/755).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The accounts in <see cref="MerchantAccountStatus.Active"/>.</returns>
    Task<List<MerchantAccountAggregate>> GetActiveAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Whether any tenant of a country has its collection account connected to a gateway.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when at least one account of the country uses the gateway.</returns>
    Task<bool> AnyConnectedToAsync(string gateway, string country, CancellationToken cancellationToken);

    /// <summary>
    /// A page of accounts, in a stable order, for the copies of other microservices.
    /// </summary>
    /// <param name="tenant">The tenant to read, or null for all of them.</param>
    /// <param name="page">The page, starting at 1.</param>
    /// <param name="pageSize">How many accounts per page.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The accounts of the page, whatever their state.</returns>
    Task<List<MerchantAccountAggregate>> GetSnapshotPageAsync(Guid? tenant, int page, int pageSize, CancellationToken cancellationToken);
}
