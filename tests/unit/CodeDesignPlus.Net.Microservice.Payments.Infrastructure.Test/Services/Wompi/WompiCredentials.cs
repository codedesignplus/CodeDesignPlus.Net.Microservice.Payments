using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Services.Wompi;

/// <summary>
/// The credentials of a Wompi account by the keys the adapter declares.
/// </summary>
internal static class WompiCredentials
{
    public static CredentialValues Values(string publicKey, string privateKey, string eventsSecret, string integritySecret, string? payoutsUserPrincipalId = null, string? payoutsApiKey = null, string? payoutsEventsSecret = null)
    {
        var values = new Dictionary<string, string>
        {
            [WompiCredentialKeys.PublicKey] = publicKey,
            [WompiCredentialKeys.PrivateKey] = privateKey,
            [WompiCredentialKeys.EventsSecret] = eventsSecret,
            [WompiCredentialKeys.IntegritySecret] = integritySecret
        };

        Add(values, WompiCredentialKeys.PayoutsUserPrincipalId, payoutsUserPrincipalId);
        Add(values, WompiCredentialKeys.PayoutsApiKey, payoutsApiKey);
        Add(values, WompiCredentialKeys.PayoutsEventsSecret, payoutsEventsSecret);

        return new CredentialValues(values);
    }

    public static MerchantCredentials Of(MerchantAccountEnvironment environment, CredentialValues values, string? payoutsSourceAccountId = null) => new("Wompi", environment, values, payoutsSourceAccountId);

    private static void Add(Dictionary<string, string> values, string key, string? value)
    {
        if (value is not null)
        {
            values[key] = value;
        }
    }
}
