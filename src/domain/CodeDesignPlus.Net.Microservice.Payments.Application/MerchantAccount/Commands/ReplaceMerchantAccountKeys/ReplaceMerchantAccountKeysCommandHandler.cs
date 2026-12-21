using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ReplaceMerchantAccountKeys;

/// <summary>
/// Replaces the collection credentials of the connected collection account of the tenant in session.
/// </summary>
/// <remarks>
/// The new credentials are validated before they replace the old ones in the Vault, so wrong ones leave the working ones
/// in place.
/// </remarks>
public class ReplaceMerchantAccountKeysCommandHandler(IMerchantAccountRepository repository, IMerchantAccountConnector connector, IMerchantAccountViews views, IUserContext user, IPubSub pubsub, IMerchantSecretsCache cache) : ICommandHandler<ReplaceMerchantAccountKeysCommand, MerchantAccountDto>
{
    public async ValueTask<MerchantAccountDto> Handle(ReplaceMerchantAccountKeysCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var tenant = user.Tenant;

        var current = await repository.GetByTenantAsync(tenant, cancellationToken);

        ApplicationGuard.IsTrue(current is null || current.Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Domain.Errors.MerchantAccountIsNotConnected);

        var connection = await connector.ValidateCollectAsync(current!, current!.Provider!, request.Credentials, cancellationToken);

        MerchantAccountAggregate saved = null!;

        await repository.UpdateWithRetryAsync(async () => (await repository.GetByTenantAsync(tenant, cancellationToken))!, account =>
        {
            account.ReplaceKeys(connection, user.IdUser);

            saved = account;

            return true;
        }, cancellationToken);

        cache.Forget(saved.Id);

        await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);

        return await views.ViewAsync(saved, cancellationToken);
    }
}
