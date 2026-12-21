namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

/// <summary>
/// The catalog of gateways by country and currency.
/// </summary>
public interface IPaymentGatewayCountryRepository : IRepositoryBase
{
    /// <summary>
    /// The entries of a gateway in a country, one per currency, offered or not.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The entries; empty when the gateway is not in the catalog of the country.</returns>
    Task<List<PaymentGatewayCountryAggregate>> GetByGatewayAndCountryAsync(string gateway, string country, CancellationToken cancellationToken);

    /// <summary>
    /// The entries of a gateway in a currency, in any country. For the platform's own account, which has no country.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="currency">ISO 4217 currency.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The entries.</returns>
    Task<List<PaymentGatewayCountryAggregate>> GetByGatewayAndCurrencyAsync(string gateway, string currency, CancellationToken cancellationToken);

    /// <summary>
    /// The gateways offered in a country.
    /// </summary>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The offered entries.</returns>
    Task<List<PaymentGatewayCountryAggregate>> GetOfferedByCountryAsync(string country, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new entry unless one with its id already exists.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when it already existed.</returns>
    Task<bool> CreateIfAbsentAsync(PaymentGatewayCountryAggregate entry, CancellationToken cancellationToken);
}
