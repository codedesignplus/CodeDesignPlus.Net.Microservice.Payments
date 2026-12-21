using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccountPayouts;

/// <summary>
/// Connects the payouts of the connected collection account of the tenant in session: the credentials of the gateway's
/// payouts product and the account the payouts are paid from. Connecting them again replaces the ones there were.
/// </summary>
/// <remarks>
/// The credentials are checked with the gateway in the environment of the collection account before anything is stored.
/// </remarks>
/// <param name="Credentials">The payouts credentials, by the key the gateway declares in <c>GET api/PaymentGateway</c> for the payouts group. The secret ones are never returned.</param>
/// <param name="SourceAccountId">The id of the account the payouts are paid from, one of the ones <c>POST api/MerchantAccount/payouts/source-accounts</c> lists. <example>WOMPI_ACCOUNT</example></param>
public record ConnectMerchantAccountPayoutsCommand(Dictionary<string, string> Credentials, string SourceAccountId) : ICommand<MerchantAccountDto>
{
    /// <summary>
    /// Never prints a credential.
    /// </summary>
    /// <returns>A redacted description.</returns>
    public override string ToString() => $"{nameof(ConnectMerchantAccountPayoutsCommand)} {{ SourceAccountId = {SourceAccountId} }}";
}

public class ConnectMerchantAccountPayoutsCommandValidator : AbstractValidator<ConnectMerchantAccountPayoutsCommand>
{
    public ConnectMerchantAccountPayoutsCommandValidator()
    {
        RuleFor(x => x.Credentials).NotEmpty();
        RuleFor(x => x.SourceAccountId).NotEmpty().MaximumLength(100);
    }
}

/// <summary>
/// Validates the payouts credentials against the gateway and keeps them, sealed, on the account.
/// </summary>
public class ConnectMerchantAccountPayoutsCommandHandler(IMerchantAccountRepository repository, IMerchantAccountConnector connector, IMerchantAccountViews views, IUserContext user, Security.Abstractions.ITenant tenantContext, IPubSub pubsub, IMerchantSecretsCache cache) : ICommandHandler<ConnectMerchantAccountPayoutsCommand, MerchantAccountDto>
{
    public async ValueTask<MerchantAccountDto> Handle(ConnectMerchantAccountPayoutsCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var tenant = user.Tenant;

        var current = await repository.GetByTenantAsync(tenant, cancellationToken);

        ApplicationGuard.IsNull(current, Domain.Errors.MerchantAccountIsNotConnected);

        var connection = await connector.ValidatePayoutsAsync(current!, request.Credentials, request.SourceAccountId, tenantContext.Currency.Code, cancellationToken);

        MerchantAccountAggregate saved = null!;

        await repository.UpdateWithRetryAsync(async () => (await repository.GetByTenantAsync(tenant, cancellationToken))!, account =>
        {
            account.ConnectPayouts(connection, user.IdUser);

            saved = account;

            return true;
        }, cancellationToken);

        cache.Forget(saved.Id);

        await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);

        return await views.ViewAsync(saved, cancellationToken);
    }
}
