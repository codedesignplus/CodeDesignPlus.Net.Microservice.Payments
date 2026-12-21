using Newtonsoft.Json.Linq;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Gateways;

/// <summary>
/// The texts a gateway shows on the screen that connects it, read from the embedded <c>gateway.{code}.json</c> with one
/// entry per language, the same four languages of the errors.
/// </summary>
public sealed class GatewayTextsResource
{
    /// <summary>
    /// The language used when the requested one has no texts.
    /// </summary>
    public const string FallbackLanguage = "en";

    private readonly Dictionary<string, GatewayTexts> byLanguage;

    private GatewayTextsResource(Dictionary<string, GatewayTexts> byLanguage)
    {
        this.byLanguage = byLanguage;
    }

    /// <summary>
    /// The languages with texts.
    /// </summary>
    public IReadOnlyCollection<string> Languages => byLanguage.Keys;

    /// <summary>
    /// Reads the texts of a gateway from the resources of this assembly.
    /// </summary>
    /// <param name="code">The code of the gateway, as it is in the name of the resource (<c>wompi</c>).</param>
    /// <returns>The texts.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the resource is missing or has no fallback language: a deployment error, not a request one.</exception>
    public static GatewayTextsResource Load(string code)
    {
        var name = $"gateway.{code.ToLowerInvariant()}.json";

        using var stream = typeof(GatewayTextsResource).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"The texts of the gateway {code} are not embedded ({name}).");
        using var reader = new StreamReader(stream);

        var root = JObject.Parse(reader.ReadToEnd());

        var byLanguage = root.Properties().ToDictionary(x => x.Name, x => Read((JObject)x.Value), StringComparer.OrdinalIgnoreCase);

        if (!byLanguage.ContainsKey(FallbackLanguage))
        {
            throw new InvalidOperationException($"The texts of the gateway {code} have no '{FallbackLanguage}' entry.");
        }

        return new GatewayTextsResource(byLanguage);
    }

    /// <summary>
    /// The texts in a language, or in <see cref="FallbackLanguage"/> when it has none.
    /// </summary>
    /// <param name="language">A language code.</param>
    /// <returns>The texts.</returns>
    public GatewayTexts In(string? language)
    {
        var code = language?.Split('-', '_')[0];

        return !string.IsNullOrWhiteSpace(code) && byLanguage.TryGetValue(code, out var texts) ? texts : byLanguage[FallbackLanguage];
    }

    private static GatewayTexts Read(JObject entry)
    {
        var groups = new Dictionary<GatewayCredentialGroup, GatewayGroupTexts>();

        foreach (var group in (entry["groups"] as JObject)?.Properties() ?? [])
        {
            if (Enum.TryParse<GatewayCredentialGroup>(group.Name, out var key))
            {
                groups[key] = new GatewayGroupTexts(group.Value.Value<string>("title") ?? group.Name, group.Value.Value<string>("help"));
            }
        }

        var credentials = new Dictionary<string, GatewayCredentialTexts>(StringComparer.Ordinal);

        foreach (var credential in (entry["credentials"] as JObject)?.Properties() ?? [])
        {
            var steps = (credential.Value["steps"] as JArray)?.Values<string>().Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList() ?? [];

            credentials[credential.Name] = new GatewayCredentialTexts(credential.Value.Value<string>("label") ?? credential.Name, credential.Value.Value<string>("help"), steps);
        }

        return new GatewayTexts(entry.Value<string>("name") ?? string.Empty, entry.Value<string>("description"), groups, credentials);
    }
}
