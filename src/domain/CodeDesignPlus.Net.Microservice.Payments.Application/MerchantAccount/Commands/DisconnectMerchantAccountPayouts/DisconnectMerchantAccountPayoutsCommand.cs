using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.DisconnectMerchantAccountPayouts;

/// <summary>
/// Disconnects the payouts of the collection account of the tenant in session and deletes their credentials; the account
/// keeps collecting.
/// </summary>
public record DisconnectMerchantAccountPayoutsCommand : ICommand<MerchantAccountDto>;

/// <summary>
/// Forgets the ciphertext of the payouts credentials: without it the Vault has nothing to decrypt.
/// </summary>
public class DisconnectMerchantAccountPayoutsCommandHandler(IMerchantAccountRepository repository, IMerchantAccountViews views, IMerchantSecretsCache cache, IUserContext user, IPubSub pubsub) : ICommandHandler<DisconnectMerchantAccountPayoutsCommand, MerchantAccountDto>
{
    public async ValueTask<MerchantAccountDto> Handle(DisconnectMerchantAccountPayoutsCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var tenant = user.Tenant;

        var current = await repository.GetByTenantAsync(tenant, cancellationToken);

        ApplicationGuard.IsTrue(current?.PayoutsCredentials is null, Errors.PayoutsAreNotEnabled);

        MerchantAccountAggregate saved = null!;

        await repository.UpdateWithRetryAsync(async () => (await repository.GetByTenantAsync(tenant, cancellationToken))!, account =>
        {
            account.DisconnectPayouts(user.IdUser);

            saved = account;

            return true;
        }, cancellationToken);

        cache.Forget(saved.Id);

        await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);

        return await views.ViewAsync(saved, cancellationToken);
    }
}
