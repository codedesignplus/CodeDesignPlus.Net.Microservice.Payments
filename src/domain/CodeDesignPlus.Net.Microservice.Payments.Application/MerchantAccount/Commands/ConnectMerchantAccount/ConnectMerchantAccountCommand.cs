using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;

/// <summary>
/// Connects the collection account of the tenant in session to a gateway of the catalog of its country, with the
/// collection credentials of its own merchant.
/// </summary>
/// <remarks>
/// The credentials are checked against what the gateway declares and with the gateway itself before anything is stored,
/// and the secret ones are kept in a secrets vault. The payouts are connected apart.
/// </remarks>
/// <param name="Gateway">The code of the gateway, one of the ones offered for the country of the tenant. <example>Wompi</example></param>
/// <param name="Credentials">The collection credentials, by the key the gateway declares in <c>GET api/PaymentGateway</c> (each up to its <c>maxLength</c>). The secret ones are never returned.</param>
public record ConnectMerchantAccountCommand(string Gateway, Dictionary<string, string> Credentials) : ICommand<MerchantAccountDto>
{
    /// <summary>
    /// Never prints a credential.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(ConnectMerchantAccountCommand)} {{ Gateway = {Gateway} }}";
}

public class ConnectMerchantAccountCommandValidator : AbstractValidator<ConnectMerchantAccountCommand>
{
    public ConnectMerchantAccountCommandValidator()
    {
        RuleFor(x => x.Gateway).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Credentials).NotEmpty();
    }
}
