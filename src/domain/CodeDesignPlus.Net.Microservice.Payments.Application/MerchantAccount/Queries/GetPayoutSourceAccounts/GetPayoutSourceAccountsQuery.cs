using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetPayoutSourceAccounts;

/// <summary>
/// The accounts the gateway of the collection account of the tenant in session can pay third parties from, asked with
/// the payouts credentials the tenant is about to connect. Nothing is stored.
/// </summary>
/// <param name="Credentials">The payouts credentials, by the key the gateway declares in <c>GET api/PaymentGateway</c> for the payouts group.</param>
public record GetPayoutSourceAccountsQuery(Dictionary<string, string> Credentials) : IQuery<List<PayoutSourceAccountOptionDto>>
{
    /// <summary>
    /// Never prints a credential.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(GetPayoutSourceAccountsQuery)} {{ redacted }}";
}

public class GetPayoutSourceAccountsQueryValidator : AbstractValidator<GetPayoutSourceAccountsQuery>
{
    public GetPayoutSourceAccountsQueryValidator()
    {
        RuleFor(x => x.Credentials).NotEmpty();
    }
}

/// <summary>
/// Asks the gateway in the environment of the account; credentials of the other environment are told apart.
/// </summary>
public class GetPayoutSourceAccountsQueryHandler(IMerchantAccountRepository repository, IMerchantAccountConnector connector, IUserContext user, Security.Abstractions.ITenant tenantContext) : IQueryHandler<GetPayoutSourceAccountsQuery, List<PayoutSourceAccountOptionDto>>
{
    public async ValueTask<List<PayoutSourceAccountOptionDto>> Handle(GetPayoutSourceAccountsQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var account = await repository.GetByTenantAsync(user.Tenant, cancellationToken);

        ApplicationGuard.IsNull(account, Domain.Errors.MerchantAccountIsNotConnected);

        var options = await connector.ListSourceAccountsAsync(account!, request.Credentials, tenantContext.Currency.Code, cancellationToken);

        return [.. options.Select(PayoutSourceAccountOptionDto.From)];
    }
}
