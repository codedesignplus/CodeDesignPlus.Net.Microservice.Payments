using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;

/// <summary>
/// Connects the collection account of the tenant in session.
/// </summary>
/// <remarks>
/// A tenant created before collection accounts existed has none: it is created here, with the country of the tenant in
/// session, exactly as the consumer of the tenant's creation would have done.
/// </remarks>
public class ConnectMerchantAccountCommandHandler(IMerchantAccountRepository repository, IMerchantAccountConnector connector, IMerchantAccountViews views, IUserContext user, Security.Abstractions.ITenant tenantContext, IPubSub pubsub, IMerchantSecretsCache cache) : ICommandHandler<ConnectMerchantAccountCommand, MerchantAccountDto>
{
    public async ValueTask<MerchantAccountDto> Handle(ConnectMerchantAccountCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var tenant = user.Tenant;

        var current = await LoadAsync(tenant, cancellationToken);

        // Checked before storing anything: connecting over a connected account would overwrite the keys that work.
        ApplicationGuard.IsTrue(current.Status is not (MerchantAccountStatus.PendingConnection or MerchantAccountStatus.Disabled), Domain.Errors.MerchantAccountIsAlreadyConnected);

        var connection = await connector.ValidateCollectAsync(current, request.Gateway, request.Credentials, cancellationToken);

        MerchantAccountAggregate saved = null!;

        await repository.UpdateWithRetryAsync(() => LoadAsync(tenant, cancellationToken), account =>
        {
            account.Connect(connection, user.IdUser);

            saved = account;

            return true;
        }, cancellationToken);

        cache.Forget(saved.Id);

        await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);

        return await views.ViewAsync(saved, cancellationToken);
    }

    private async Task<MerchantAccountAggregate> LoadAsync(Guid tenant, CancellationToken cancellationToken)
    {
        return await repository.GetByTenantAsync(tenant, cancellationToken)
            ?? MerchantAccountAggregate.CreatePending(tenant, tenantContext.Country.Alpha2, user.IdUser);
    }
}
