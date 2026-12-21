using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;

/// <summary>
/// Reads in the catalog of gateways what a gateway publishes for an account: its rates and its minimums (pendings/792).
/// </summary>
public interface IPaymentGatewayTerms
{
    /// <summary>
    /// The entry of the catalog that applies to an operation in a currency.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">Country of the tenant, or null for the platform's own account, which has none: then the entry of the gateway in that currency of any country.</param>
    /// <param name="currency">ISO 4217 currency of the operation.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The entry, or null when the catalog has none.</returns>
    Task<PaymentGatewayCountryAggregate?> FindAsync(string? gateway, string? country, string? currency, CancellationToken cancellationToken);

    /// <summary>
    /// Every entry of a gateway in a country, one per currency.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">Country of the tenant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The entries; empty when the gateway is not in the catalog of the country.</returns>
    Task<List<PaymentGatewayCountryAggregate>> OfAsync(string? gateway, string? country, CancellationToken cancellationToken);
}

/// <summary>
/// The catalog of gateways, read with the repository. An entry removed from the catalog no longer applies.
/// </summary>
public sealed class PaymentGatewayTerms(IPaymentGatewayCountryRepository repository) : IPaymentGatewayTerms
{
    /// <inheritdoc/>
    public async Task<PaymentGatewayCountryAggregate?> FindAsync(string? gateway, string? country, string? currency, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(gateway) || string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        var entries = string.IsNullOrWhiteSpace(country)
            ? await repository.GetByGatewayAndCurrencyAsync(gateway, currency, cancellationToken)
            : await repository.GetByGatewayAndCountryAsync(gateway, country, cancellationToken);

        return entries.FirstOrDefault(x => string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public async Task<List<PaymentGatewayCountryAggregate>> OfAsync(string? gateway, string? country, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(gateway) || string.IsNullOrWhiteSpace(country))
        {
            return [];
        }

        return await repository.GetByGatewayAndCountryAsync(gateway, country, cancellationToken);
    }

    /// <summary>
    /// The smallest payment that is charged online: the larger of the gateway's and the tenant's, in the same currency
    /// (pendings/660). A tenant can raise the gateway's minimum, never lower it.
    /// </summary>
    /// <param name="gatewayMinimum">The gateway's minimum in the currency of the payment, or null when the catalog has none.</param>
    /// <param name="accountMinimum">The tenant's own minimum, or null when it has none.</param>
    /// <param name="currency">ISO 4217 currency of the payment.</param>
    /// <returns>The minimum, or null when neither sets one in that currency.</returns>
    public static Money? EffectiveMinimum(Money? gatewayMinimum, Money? accountMinimum, string currency)
    {
        var gateway = gatewayMinimum is not null && string.Equals(gatewayMinimum.Currency, currency, StringComparison.OrdinalIgnoreCase) ? gatewayMinimum : null;
        var own = accountMinimum is not null && string.Equals(accountMinimum.Currency, currency, StringComparison.OrdinalIgnoreCase) ? accountMinimum : null;

        if (gateway is null || own is null)
        {
            return gateway ?? own;
        }

        return own.Amount > gateway.Amount ? own : gateway;
    }
}
