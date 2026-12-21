namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// Finds the adapter of a provider by its code, one capability at a time.
/// </summary>
public interface IPaymentProviderFactory
{
    /// <summary>
    /// The collection capability of a provider.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The adapter that collects with that provider.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown when no adapter serves the provider.</exception>
    ICollectProvider GetCollect(string provider);

    /// <summary>
    /// The capability that validates a merchant's keys.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The adapter that validates keys of that provider.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown when no adapter serves the provider.</exception>
    IMerchantCredentialsProvider GetCredentials(string provider);

    /// <summary>
    /// The payouts capability of a provider.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The adapter that pays third parties with that provider.</returns>
    /// <exception cref="Exceptions.CodeDesignPlusException">Thrown when the provider cannot pay third parties.</exception>
    IPayoutProvider GetPayouts(string provider);

    /// <summary>
    /// The refunds capability of a provider, which not every provider has.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The adapter that reads refund events of that provider, or null when it has none.</returns>
    IRefundProvider? FindRefunds(string provider);

    /// <summary>
    /// The capability that tells the settlements a provider paid out, which not every provider has (Kappali pendings/755).
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The adapter that reads the settlements of that provider, or null when it has none.</returns>
    ISettlementProvider? FindSettlements(string provider);

    /// <summary>
    /// Every gateway this service has an adapter for.
    /// </summary>
    /// <returns>The gateways, by code.</returns>
    IReadOnlyList<IPaymentGateway> GetGateways();

    /// <summary>
    /// The gateway of a code.
    /// </summary>
    /// <param name="provider">The gateway code.</param>
    /// <returns>The gateway, or null when no adapter serves it.</returns>
    IPaymentGateway? FindGateway(string? provider);

    /// <summary>
    /// What a gateway can do: the capabilities its adapter implements.
    /// </summary>
    /// <param name="provider">The gateway code.</param>
    /// <returns>The capabilities; empty when no adapter serves it.</returns>
    IReadOnlyList<PaymentGatewayCapability> CapabilitiesOf(string? provider);
}
