using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;

/// <summary>
/// A group of credentials checked against what the gateway declares, before anyone asks the gateway about them.
/// </summary>
/// <param name="Values">The values, trimmed, by key: exactly the ones the group declares.</param>
/// <param name="Environment">The environment the formats tell, or null when no credential of the group tells it.</param>
public sealed record ValidatedCredentials(CredentialValues Values, MerchantAccountEnvironment? Environment);

/// <summary>
/// Checks the credentials a tenant pastes against the declaration of the gateway: none missing, none the gateway does not
/// ask for, each with its format, and all of one environment.
/// </summary>
/// <remarks>
/// It only reads the declaration: whether the gateway accepts them is asked afterwards by its adapter. Each rejection names
/// the credential by its label in the language of the request, so the person knows which field to fix.
/// </remarks>
public static class GatewayCredentialsValidator
{
    /// <summary>
    /// Checks a group of credentials.
    /// </summary>
    /// <param name="gateway">The gateway.</param>
    /// <param name="group">The group the credentials are for.</param>
    /// <param name="input">The credentials as the tenant pasted them, by key.</param>
    /// <returns>The checked credentials and the environment they tell.</returns>
    /// <exception cref="CodeDesignPlusException">Thrown when a credential is missing, unknown, malformed or of another environment.</exception>
    public static ValidatedCredentials Validate(IPaymentGateway gateway, GatewayCredentialGroup group, IReadOnlyDictionary<string, string>? input)
    {
        ArgumentNullException.ThrowIfNull(gateway);

        var declared = gateway.Declaration.Of(group);
        var texts = gateway.TextsIn(ErrorLanguage.Current);
        var given = input ?? new Dictionary<string, string>();

        ApplicationGuard.IsTrue(declared.Count == 0, Errors.PaymentGatewayHasNoSuchCredentials);

        var unknown = given.Keys.FirstOrDefault(key => !declared.Any(x => string.Equals(x.Key, key, StringComparison.Ordinal)));

        ApplicationGuard.IsNotNull(unknown, Errors.CredentialIsNotDeclared.With(unknown ?? string.Empty));

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var environments = new HashSet<MerchantAccountEnvironment>();
        MerchantAccountEnvironment? decided = null;

        foreach (var credential in declared)
        {
            var label = texts.LabelOf(credential.Key);
            var value = given.TryGetValue(credential.Key, out var raw) ? raw?.Trim() : null;

            ApplicationGuard.IsNullOrEmpty(value, Errors.CredentialIsMissing.With(label));
            ApplicationGuard.IsFalse(credential.Matches(value!), Errors.CredentialFormatIsInvalid.With(label));

            if (credential.EnvironmentOf(value!) is { } environment)
            {
                environments.Add(environment);

                if (credential.DecidesEnvironment)
                {
                    decided = environment;
                }
            }

            values[credential.Key] = value!;
        }

        // Test and live credentials mixed would charge for real and then reject every event the gateway signs.
        ApplicationGuard.IsTrue(environments.Count > 1, Errors.CredentialsEnvironmentMismatch);

        return new ValidatedCredentials(new CredentialValues(values), decided ?? (environments.Count == 1 ? environments.First() : null));
    }
}
