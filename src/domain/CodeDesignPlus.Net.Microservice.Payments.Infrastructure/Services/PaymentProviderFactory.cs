using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Extensions;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;

/// <summary>
/// Finds a provider's adapter by its code among the registered ones. Adding a provider is registering its adapter;
/// nothing here changes.
/// </summary>
public sealed class PaymentProviderFactory(IEnumerable<IPaymentGateway> gateways, IEnumerable<ICollectProvider> collectProviders, IEnumerable<IMerchantCredentialsProvider> credentialsProviders, IEnumerable<IPayoutProvider> payoutProviders, IEnumerable<IRefundProvider> refundProviders, IEnumerable<ISettlementProvider> settlementProviders) : IPaymentProviderFactory
{
    /// <inheritdoc/>
    public ICollectProvider GetCollect(string provider) => Find(collectProviders, provider, AppErrors.PaymentProviderNotSupported);

    /// <inheritdoc/>
    public IMerchantCredentialsProvider GetCredentials(string provider) => Find(credentialsProviders, provider, AppErrors.PaymentProviderNotSupported);

    /// <inheritdoc/>
    public IPayoutProvider GetPayouts(string provider) => Find(payoutProviders, provider, AppErrors.PaymentProviderCannotPayThirdParties);

    /// <inheritdoc/>
    public IRefundProvider? FindRefunds(string provider) => refundProviders.FirstOrDefault(x => string.Equals(x.Code, provider, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc/>
    public ISettlementProvider? FindSettlements(string provider) => settlementProviders.FirstOrDefault(x => string.Equals(x.Code, provider, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc/>
    public IReadOnlyList<IPaymentGateway> GetGateways() => [.. gateways];

    /// <inheritdoc/>
    public IPaymentGateway? FindGateway(string? provider) => string.IsNullOrWhiteSpace(provider) ? null : gateways.FirstOrDefault(x => string.Equals(x.Code, provider.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc/>
    /// <remarks>
    /// Read from the capabilities each adapter registers, never declared apart: what a gateway can do is what this service
    /// can make it do. Sending a settlement to the merchant's bank on demand has no adapter yet, so no gateway offers it.
    /// </remarks>
    public IReadOnlyList<PaymentGatewayCapability> CapabilitiesOf(string? provider)
    {
        if (FindGateway(provider) is not { } gateway)
        {
            return [];
        }

        var capabilities = new List<PaymentGatewayCapability>();

        if (Serves(collectProviders, gateway.Code))
        {
            capabilities.Add(PaymentGatewayCapability.Collect);
        }

        if (Serves(settlementProviders, gateway.Code))
        {
            capabilities.Add(PaymentGatewayCapability.Settlements);
        }

        if (Serves(payoutProviders, gateway.Code))
        {
            capabilities.Add(PaymentGatewayCapability.Payouts);
        }

        if (Serves(refundProviders, gateway.Code))
        {
            capabilities.Add(PaymentGatewayCapability.Refunds);
        }

        return capabilities;
    }

    private static bool Serves<T>(IEnumerable<T> providers, string code) where T : IPaymentProvider => providers.Any(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

    private static T Find<T>(IEnumerable<T> providers, string provider, Error error) where T : IPaymentProvider
    {
        var found = providers.FirstOrDefault(x => string.Equals(x.Code, provider, StringComparison.OrdinalIgnoreCase));

        if (found is null)
        {
            throw new CodeDesignPlusException(Layer.Application, error.GetCode(), error.GetMessage());
        }

        return found;
    }
}
