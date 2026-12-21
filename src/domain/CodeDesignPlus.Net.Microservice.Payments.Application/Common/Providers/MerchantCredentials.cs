using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// Credentials of a gateway in clear, by the key its adapter declares (for example <c>privateKey</c>), for the one operation
/// that needs them.
/// </summary>
/// <remarks>
/// <see cref="ToString"/> is overridden on purpose: a record prints every member, and a secret that reaches a log line ends
/// up in the observability backend, which is exactly where it must never be.
/// </remarks>
public sealed class CredentialValues
{
    private readonly Dictionary<string, string> values;

    /// <summary>
    /// Creates the credentials from their values by key.
    /// </summary>
    /// <param name="values">The values by key.</param>
    public CredentialValues(IReadOnlyDictionary<string, string>? values)
    {
        this.values = new Dictionary<string, string>(values ?? new Dictionary<string, string>(), StringComparer.Ordinal);
    }

    /// <summary>
    /// No credentials.
    /// </summary>
    public static CredentialValues Empty { get; } = new(null);

    /// <summary>
    /// The keys there are values for.
    /// </summary>
    public IReadOnlyCollection<string> Keys => values.Keys;

    /// <summary>
    /// The value of a credential, or null when there is none.
    /// </summary>
    /// <param name="key">The key the gateway declares.</param>
    /// <returns>The value, or null.</returns>
    public string? Find(string key) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    /// <summary>
    /// Whether there is a value for every key.
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <returns>True when none is missing.</returns>
    public bool Has(params string[] keys) => keys.All(x => Find(x) is not null);

    /// <summary>
    /// These credentials together with others; on a repeated key, the other's value wins.
    /// </summary>
    /// <param name="other">The other credentials.</param>
    /// <returns>Both together.</returns>
    public CredentialValues With(CredentialValues other)
    {
        ArgumentNullException.ThrowIfNull(other);

        var merged = new Dictionary<string, string>(values, StringComparer.Ordinal);

        foreach (var (key, value) in other.values)
        {
            merged[key] = value;
        }

        return new CredentialValues(merged);
    }

    /// <summary>
    /// The values by key, for the cipher and the validation. Never log it.
    /// </summary>
    /// <returns>A copy of the values.</returns>
    public Dictionary<string, string> ToDictionary() => new(values, StringComparer.Ordinal);

    /// <summary>
    /// The last four characters of a secret, which is all the platform ever shows of it.
    /// </summary>
    /// <param name="secret">The secret.</param>
    /// <returns>Its last four characters, or the whole value when it is shorter.</returns>
    public static string HintOf(string secret) => secret.Length <= 4 ? secret : secret[^4..];

    /// <summary>
    /// Never prints a value.
    /// </summary>
    /// <returns>A redacted description with the keys only.</returns>
    public override string ToString() => $"{nameof(CredentialValues)} {{ redacted, keys: {string.Join(", ", values.Keys)} }}";
}

/// <summary>
/// Everything a gateway adapter needs to act on behalf of a merchant account.
/// </summary>
/// <param name="Provider">Code of the gateway of the account.</param>
/// <param name="Environment">Gateway environment the credentials belong to.</param>
/// <param name="Values">Every credential of the account in clear, collection and payouts, by the key the gateway declares.</param>
/// <param name="PayoutsSourceAccountId">Gateway account the payouts are paid from, when payouts are connected.</param>
public sealed record MerchantCredentials(string Provider, MerchantAccountEnvironment Environment, CredentialValues Values, string? PayoutsSourceAccountId)
{
    /// <summary>
    /// Rejections of these keys the account has counted since they last worked; 0 for the platform's account.
    /// </summary>
    public int PendingRejections { get; init; }

    /// <summary>
    /// ISO 3166-1 alpha-2 country of the tenant, which selects the gateway's terms in the catalog; null for the platform's
    /// account, which has no country.
    /// </summary>
    public string? Country { get; init; }

    /// <summary>
    /// The smallest payment the tenant accepts online, when it set one on its collection account; null for the platform's
    /// account, which only has the gateway's (pendings/660).
    /// </summary>
    public Money? MinimumAmount { get; init; }

    /// <summary>
    /// Never prints a secret.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(MerchantCredentials)} {{ Provider = {Provider}, Environment = {Environment} }}";
}
