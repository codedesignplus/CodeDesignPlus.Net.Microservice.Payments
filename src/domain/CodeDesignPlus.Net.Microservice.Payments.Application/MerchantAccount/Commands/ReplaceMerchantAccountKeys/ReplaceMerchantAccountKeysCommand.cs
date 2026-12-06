using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ReplaceMerchantAccountKeys;

/// <summary>
/// Replaces the keys of the connected collection account of the tenant in session, after it rotated them on the provider's panel.
/// </summary>
/// <remarks>
/// The keys are checked with the provider before anything is stored, and the secrets are kept in a secrets vault.
/// </remarks>
/// <param name="PublicKey">The public key of the merchant, from the provider's panel (up to 256 characters).</param>
/// <param name="PrivateKey">The private key of the merchant (up to 256 characters). It is never returned.</param>
/// <param name="EventsSecret">The secret the provider signs its events with (up to 256 characters). It is never returned.</param>
/// <param name="IntegritySecret">The secret that signs the payment page of the provider (up to 256 characters). It is never returned.</param>
/// <param name="PayoutsPrincipalId">The user principal of the payouts API. Leave it out when payouts are not used.</param>
/// <param name="PayoutsApiKey">The key of the payouts API. Leave it out when payouts are not used; it is never returned.</param>
/// <param name="PayoutsSourceAccountId">The account at the provider the payouts are paid from. Leave it out when payouts are not used.</param>
public record ReplaceMerchantAccountKeysCommand(string PublicKey, string PrivateKey, string EventsSecret, string IntegritySecret, string? PayoutsPrincipalId, string? PayoutsApiKey, string? PayoutsSourceAccountId) : ICommand<MerchantAccountDto>
{
    /// <summary>
    /// The keys, as the connector reads them.
    /// </summary>
    /// <returns>The keys of the command.</returns>
    public MerchantKeys ToKeys() => new(PublicKey, PrivateKey, EventsSecret, IntegritySecret, PayoutsPrincipalId, PayoutsApiKey, PayoutsSourceAccountId);

    /// <summary>
    /// Never prints a secret.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(ReplaceMerchantAccountKeysCommand)} {{ PublicKey = {PublicKey} }}";
}

public class ReplaceMerchantAccountKeysCommandValidator : AbstractValidator<ReplaceMerchantAccountKeysCommand>
{
    public ReplaceMerchantAccountKeysCommandValidator()
    {
        RuleFor(x => x.PublicKey).NotEmpty().MaximumLength(256);
        RuleFor(x => x.PrivateKey).NotEmpty().MaximumLength(256);
        RuleFor(x => x.EventsSecret).NotEmpty().MaximumLength(256);
        RuleFor(x => x.IntegritySecret).NotEmpty().MaximumLength(256);
        RuleFor(x => x.PayoutsPrincipalId).MaximumLength(256);
        RuleFor(x => x.PayoutsApiKey).MaximumLength(256);
        RuleFor(x => x.PayoutsSourceAccountId).MaximumLength(256);
    }
}
