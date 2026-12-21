using System.Text.RegularExpressions;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

/// <summary>
/// What a gateway can do. Each one is a capability its adapter implements; the screens offer only those it has.
/// </summary>
/// <remarks>
/// An enum and not a catalog (rule 27): each value is an interface of the code, and an administrator cannot add one
/// without an adapter that implements it.
/// </remarks>
public enum PaymentGatewayCapability
{
    /// <summary>
    /// Collects payments through its hosted page.
    /// </summary>
    Collect = 1,

    /// <summary>
    /// Tells the settlements it paid out to the merchant's bank.
    /// </summary>
    Settlements = 2,

    /// <summary>
    /// Pays third parties out of the merchant's balance.
    /// </summary>
    Payouts = 3,

    /// <summary>
    /// Sends the merchant's balance to its own bank account on request.
    /// </summary>
    SendToBank = 4,

    /// <summary>
    /// Reports refunds of collected payments.
    /// </summary>
    Refunds = 5
}

/// <summary>
/// The groups of credentials of a gateway, each connected on its own: an account can collect without paying third parties.
/// </summary>
/// <remarks>
/// An enum and not a catalog (rule 27): each group is an operation of the code with its own command.
/// </remarks>
public enum GatewayCredentialGroup
{
    /// <summary>
    /// The credentials to collect.
    /// </summary>
    Collect = 1,

    /// <summary>
    /// The credentials to pay third parties.
    /// </summary>
    Payouts = 2
}

/// <summary>
/// A credential a gateway asks for, as its adapter declares it.
/// </summary>
/// <param name="Key">Key of the credential, stable and unique in the gateway (for example <c>publicKey</c>).</param>
/// <param name="Group">Group the credential belongs to.</param>
/// <param name="IsSecret">Whether it is a secret: sealed by the Vault and never shown again, only its last four characters.</param>
/// <param name="DecidesEnvironment">Whether its format tells the environment of the account (test or live).</param>
/// <param name="SandboxPrefix">The prefix of its test values, when the gateway gives one.</param>
/// <param name="ProductionPrefix">The prefix of its live values, when the gateway gives one.</param>
/// <param name="Pattern">A regular expression its values match, when the gateway documents one.</param>
/// <param name="MaxLength">The longest value accepted.</param>
public sealed record GatewayCredential(string Key, GatewayCredentialGroup Group, bool IsSecret, bool DecidesEnvironment, string? SandboxPrefix, string? ProductionPrefix, string? Pattern, int MaxLength)
{
    /// <summary>
    /// The environment a value belongs to by its prefix.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The environment, or null when the credential has no prefixes or the value carries none of them.</returns>
    public MerchantAccountEnvironment? EnvironmentOf(string value)
    {
        if (!string.IsNullOrEmpty(SandboxPrefix) && value.StartsWith(SandboxPrefix, StringComparison.Ordinal))
        {
            return MerchantAccountEnvironment.Sandbox;
        }

        if (!string.IsNullOrEmpty(ProductionPrefix) && value.StartsWith(ProductionPrefix, StringComparison.Ordinal))
        {
            return MerchantAccountEnvironment.Production;
        }

        return null;
    }

    /// <summary>
    /// Whether a value has the format the gateway gives: one of its prefixes, when it has them, and its pattern, when it
    /// has one.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>True when it has the format.</returns>
    public bool Matches(string value)
    {
        if (value.Length > MaxLength)
        {
            return false;
        }

        var hasPrefixes = !string.IsNullOrEmpty(SandboxPrefix) || !string.IsNullOrEmpty(ProductionPrefix);

        if (hasPrefixes && EnvironmentOf(value) is null)
        {
            return false;
        }

        return string.IsNullOrEmpty(Pattern) || Regex.IsMatch(value, Pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}

/// <summary>
/// What a gateway adapter declares of itself: its code and the credentials it asks for, by group.
/// </summary>
/// <param name="Code">Code of the gateway, as the catalog and the accounts store it.</param>
/// <param name="Credentials">The credentials it asks for, in the order the screen shows them.</param>
public sealed record PaymentGatewayDeclaration(string Code, IReadOnlyList<GatewayCredential> Credentials)
{
    /// <summary>
    /// The credentials of a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>Its credentials, in order.</returns>
    public IReadOnlyList<GatewayCredential> Of(GatewayCredentialGroup group) => [.. Credentials.Where(x => x.Group == group)];
}

/// <summary>
/// The texts of a gateway in one language, for the screens that connect it.
/// </summary>
/// <param name="Name">The name of the gateway.</param>
/// <param name="Description">What the gateway is, in one sentence.</param>
/// <param name="Groups">The title and the help of each group of credentials.</param>
/// <param name="Credentials">The label, the help and the steps to get each credential, by its key.</param>
public sealed record GatewayTexts(string Name, string? Description, IReadOnlyDictionary<GatewayCredentialGroup, GatewayGroupTexts> Groups, IReadOnlyDictionary<string, GatewayCredentialTexts> Credentials)
{
    /// <summary>
    /// The label of a credential, or its key when the texts do not have it.
    /// </summary>
    /// <param name="key">The key of the credential.</param>
    /// <returns>The label.</returns>
    public string LabelOf(string key) => Credentials.TryGetValue(key, out var texts) && !string.IsNullOrWhiteSpace(texts.Label) ? texts.Label : key;
}

/// <summary>
/// The texts of a group of credentials.
/// </summary>
/// <param name="Title">The title of the section.</param>
/// <param name="Help">What the group is for and where to find it.</param>
public sealed record GatewayGroupTexts(string Title, string? Help);

/// <summary>
/// The texts of a credential.
/// </summary>
/// <param name="Label">The label of its field.</param>
/// <param name="Help">What it is.</param>
/// <param name="Steps">How to get it on the gateway's panel, step by step.</param>
public sealed record GatewayCredentialTexts(string Label, string? Help, IReadOnlyList<string> Steps);

/// <summary>
/// A gateway: its adapter declares what it asks for and gives its texts. What it can do is what its adapter implements.
/// </summary>
public interface IPaymentGateway : IPaymentProvider
{
    /// <summary>
    /// The credentials the gateway asks for.
    /// </summary>
    PaymentGatewayDeclaration Declaration { get; }

    /// <summary>
    /// The texts of the gateway in a language.
    /// </summary>
    /// <param name="language">A language code (<c>es</c>, <c>en</c>, <c>pt</c>, <c>fr</c>); any other falls back to English.</param>
    /// <returns>The texts.</returns>
    GatewayTexts TextsIn(string? language);
}
