namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

/// <summary>
/// The platform's own Wompi merchant, read from <c>Wompi:Platform</c>. It collects the subscriptions sold on the
/// landing, never a tenant's money.
/// </summary>
public sealed class WompiPlatformAccount(IOptions<WompiOptions> options) : IPlatformMerchantAccount
{
    /// <inheritdoc/>
    public MerchantCredentials? Get()
    {
        var platform = options.Value.Platform;

        if (string.IsNullOrWhiteSpace(platform.PublicKey) || string.IsNullOrWhiteSpace(platform.PrivateKey) || string.IsNullOrWhiteSpace(platform.EventsSecret) || string.IsNullOrWhiteSpace(platform.IntegritySecret))
        {
            return null;
        }

        var environment = WompiKeys.EnvironmentOf(platform.PublicKey);

        if (environment is null)
        {
            return null;
        }

        var values = new CredentialValues(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [WompiCredentialKeys.PublicKey] = platform.PublicKey,
            [WompiCredentialKeys.PrivateKey] = platform.PrivateKey,
            [WompiCredentialKeys.EventsSecret] = platform.EventsSecret,
            [WompiCredentialKeys.IntegritySecret] = platform.IntegritySecret
        });

        return new MerchantCredentials(WompiProvider.ProviderCode, environment.Value, values, null);
    }
}
