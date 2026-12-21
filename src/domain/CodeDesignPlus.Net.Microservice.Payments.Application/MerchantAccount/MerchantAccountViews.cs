using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;

/// <summary>
/// Builds the view of a collection account with what its gateway publishes in the catalog and what it can do.
/// </summary>
public interface IMerchantAccountViews
{
    /// <summary>
    /// The view of an account.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The view, without secrets.</returns>
    Task<MerchantAccountDto> ViewAsync(MerchantAccountAggregate account, CancellationToken cancellationToken);
}

/// <summary>
/// Reads the catalog entries of the account's gateway in its country and the capabilities its adapter implements.
/// </summary>
public sealed class MerchantAccountViews(IPaymentGatewayTerms terms, IPaymentProviderFactory providers, IOptions<PaymentProvidersOptions> options) : IMerchantAccountViews
{
    /// <inheritdoc/>
    public async Task<MerchantAccountDto> ViewAsync(MerchantAccountAggregate account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        var catalog = await terms.OfAsync(account.Provider, account.Country, cancellationToken);
        var capabilities = providers.CapabilitiesOf(account.Provider);
        var payoutsEventsUrl = capabilities.Contains(PaymentGatewayCapability.Payouts) ? options.Value.PayoutsEventsUrlOf(account.Provider) : null;

        return MerchantAccountDto.From(account, catalog, capabilities, options.Value.EventsUrlOf(account.Provider), payoutsEventsUrl);
    }
}
