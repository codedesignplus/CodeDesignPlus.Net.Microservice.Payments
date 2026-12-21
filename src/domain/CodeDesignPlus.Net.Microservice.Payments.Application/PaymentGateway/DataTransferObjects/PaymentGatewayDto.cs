using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.DataTransferObjects;

/// <summary>
/// A payment gateway this service can connect, as its adapter declares it: what it can do and the credentials it asks
/// for, with their texts in the language of the request.
/// </summary>
public class PaymentGatewayDto
{
    /// <summary>
    /// The code of the gateway.
    /// </summary>
    /// <example>Wompi</example>
    public string Code { get; set; } = null!;

    /// <summary>
    /// The name of the gateway.
    /// </summary>
    /// <example>Wompi</example>
    public string Name { get; set; } = null!;

    /// <summary>
    /// What the gateway is, in one sentence.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// What the gateway can do: <c>Collect</c> (1), <c>Settlements</c> (2), <c>Payouts</c> (3), <c>SendToBank</c> (4) and
    /// <c>Refunds</c> (5). What it cannot do is not offered.
    /// </summary>
    public List<PaymentGatewayCapability> Capabilities { get; set; } = [];

    /// <summary>
    /// The groups of credentials, each connected on its own: <c>Collect</c> (1) and, when the gateway pays third parties,
    /// <c>Payouts</c> (2).
    /// </summary>
    public List<PaymentGatewayCredentialGroupDto> CredentialGroups { get; set; } = [];

    /// <summary>
    /// The view of a gateway.
    /// </summary>
    /// <param name="gateway">The gateway.</param>
    /// <param name="capabilities">What its adapter implements.</param>
    /// <param name="language">The language of the texts.</param>
    /// <returns>The view.</returns>
    public static PaymentGatewayDto From(IPaymentGateway gateway, IReadOnlyList<PaymentGatewayCapability> capabilities, string? language)
    {
        ArgumentNullException.ThrowIfNull(gateway);

        var texts = gateway.TextsIn(language);

        var groups = gateway.Declaration.Credentials
            .Select(x => x.Group)
            .Distinct()
            .OrderBy(x => x)
            .Select(group => new PaymentGatewayCredentialGroupDto
            {
                Group = group,
                Title = texts.Groups.TryGetValue(group, out var groupTexts) ? groupTexts.Title : group.ToString(),
                Help = groupTexts?.Help,
                Credentials = [.. gateway.Declaration.Of(group).Select(x => PaymentGatewayCredentialDto.From(x, texts))]
            });

        return new PaymentGatewayDto
        {
            Code = gateway.Code,
            Name = texts.Name,
            Description = texts.Description,
            Capabilities = [.. capabilities],
            CredentialGroups = [.. groups]
        };
    }
}

/// <summary>
/// A group of credentials of a gateway.
/// </summary>
public class PaymentGatewayCredentialGroupDto
{
    /// <summary>
    /// The group: <c>Collect</c> (1) or <c>Payouts</c> (2).
    /// </summary>
    public GatewayCredentialGroup Group { get; set; }

    /// <summary>
    /// The title of its section.
    /// </summary>
    /// <example>Recaudo</example>
    public string Title { get; set; } = null!;

    /// <summary>
    /// What the group is for and where to find it on the gateway's panel.
    /// </summary>
    public string? Help { get; set; }

    /// <summary>
    /// Its credentials, in the order to show them.
    /// </summary>
    public List<PaymentGatewayCredentialDto> Credentials { get; set; } = [];
}

/// <summary>
/// A credential a gateway asks for.
/// </summary>
public class PaymentGatewayCredentialDto
{
    /// <summary>
    /// The key to send it with.
    /// </summary>
    /// <example>publicKey</example>
    public string Key { get; set; } = null!;

    /// <summary>
    /// The label of its field.
    /// </summary>
    /// <example>Llave pública</example>
    public string Label { get; set; } = null!;

    /// <summary>
    /// What it is.
    /// </summary>
    public string? Help { get; set; }

    /// <summary>
    /// How to get it on the gateway's panel, step by step.
    /// </summary>
    public List<string> Steps { get; set; } = [];

    /// <summary>
    /// Whether it is a secret: never shown again once connected, only its last four characters.
    /// </summary>
    /// <example>false</example>
    public bool IsSecret { get; set; }

    /// <summary>
    /// Whether its format tells the environment of the account (test or live).
    /// </summary>
    /// <example>true</example>
    public bool DecidesEnvironment { get; set; }

    /// <summary>
    /// The prefix of its test values, when the gateway gives one.
    /// </summary>
    /// <example>pub_test_</example>
    public string? SandboxPrefix { get; set; }

    /// <summary>
    /// The prefix of its live values, when the gateway gives one.
    /// </summary>
    /// <example>pub_prod_</example>
    public string? ProductionPrefix { get; set; }

    /// <summary>
    /// A regular expression its values match, when the gateway documents one.
    /// </summary>
    public string? Pattern { get; set; }

    /// <summary>
    /// The longest value accepted.
    /// </summary>
    /// <example>256</example>
    public int MaxLength { get; set; }

    /// <summary>
    /// The view of a credential.
    /// </summary>
    /// <param name="credential">The credential.</param>
    /// <param name="texts">The texts of its gateway.</param>
    /// <returns>The view.</returns>
    public static PaymentGatewayCredentialDto From(GatewayCredential credential, GatewayTexts texts)
    {
        texts.Credentials.TryGetValue(credential.Key, out var own);

        return new PaymentGatewayCredentialDto
        {
            Key = credential.Key,
            Label = texts.LabelOf(credential.Key),
            Help = own?.Help,
            Steps = [.. own?.Steps ?? []],
            IsSecret = credential.IsSecret,
            DecidesEnvironment = credential.DecidesEnvironment,
            SandboxPrefix = credential.SandboxPrefix,
            ProductionPrefix = credential.ProductionPrefix,
            Pattern = credential.Pattern,
            MaxLength = credential.MaxLength
        };
    }
}
