using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ReplaceMerchantAccountKeys;

/// <summary>
/// Replaces the collection credentials of the connected collection account of the tenant in session, after it rotated
/// them on the gateway's panel. The gateway stays the same and the payouts stay connected.
/// </summary>
/// <remarks>
/// The credentials are checked before anything is stored, and the secret ones are kept in a secrets vault.
/// </remarks>
/// <param name="Credentials">The new collection credentials, by the key the gateway declares in <c>GET api/PaymentGateway</c>. The secret ones are never returned.</param>
public record ReplaceMerchantAccountKeysCommand(Dictionary<string, string> Credentials) : ICommand<MerchantAccountDto>
{
    /// <summary>
    /// Never prints a credential.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(ReplaceMerchantAccountKeysCommand)} {{ redacted }}";
}

public class ReplaceMerchantAccountKeysCommandValidator : AbstractValidator<ReplaceMerchantAccountKeysCommand>
{
    public ReplaceMerchantAccountKeysCommandValidator()
    {
        RuleFor(x => x.Credentials).NotEmpty();
    }
}
