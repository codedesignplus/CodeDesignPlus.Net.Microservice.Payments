namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

/// <summary>
/// The catalog of banks by country (pendings/809). It belongs to the platform, not to a tenant.
/// </summary>
public interface IBankRepository : IRepositoryBase
{
    /// <summary>
    /// The bank of a country with a clearing code, active or not.
    /// </summary>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="code">The clearing code of the bank.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bank, or null when the country has none with that code.</returns>
    Task<BanksAggregate?> FindByCodeAsync(string country, string code, CancellationToken cancellationToken);

    /// <summary>
    /// The active banks of a country.
    /// </summary>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The active banks; empty when the country has none.</returns>
    Task<List<BanksAggregate>> GetActiveByCountryAsync(string country, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new bank unless one with its id already exists.
    /// </summary>
    /// <param name="bank">The bank.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when it already existed.</returns>
    Task<bool> CreateIfAbsentAsync(BanksAggregate bank, CancellationToken cancellationToken);
}
