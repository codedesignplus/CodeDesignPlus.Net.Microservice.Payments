using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ProcessPayoutEvent;

/// <summary>
/// Verifies an event posted to the payouts webhook that every merchant account of a gateway shares.
/// </summary>
/// <remarks>
/// Each merchant signs its payouts events with its own payouts events secret, so the event cannot be verified before
/// knowing whose it is: its payout reference (the id of the payout) or its batch id leads to the payout, the payout to the
/// tenant's account and the account to its secret.
/// <para>
/// For now the event is only verified and logged (pendings/660, block 1); applying <c>payout.updated</c> and
/// <c>transaction.updated</c> to the payout is block 2. An event that cannot be trusted is discarded and logged; the
/// webhook still answers 200 so the gateway does not keep retrying something that will never be accepted.
/// </para>
/// </remarks>
public class ProcessPayoutEventCommandHandler(IPayoutRepository payouts, IMerchantAccountRepository accounts, IMerchantCredentialsResolver credentialsResolver, IPaymentProviderFactory providers, ILogger<ProcessPayoutEventCommandHandler> logger) : ICommandHandler<ProcessPayoutEventCommand>
{
    public async ValueTask<Unit> Handle(ProcessPayoutEventCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var gateway = providers.GetPayouts(request.Provider);

        var notification = await gateway.ReadPayoutNotificationAsync(request.Body, cancellationToken);

        if (notification is null)
        {
            logger.LogWarning("Payouts event from {Provider} discarded: it is not an event this service knows.", gateway.Code);

            return Unit.Value;
        }

        var payout = await FindPayoutAsync(gateway.Code, notification, cancellationToken);

        if (payout is null)
        {
            logger.LogWarning("Payouts event {Event} from {Provider} discarded: no payout with reference {Reference} or batch {BatchId}.", notification.Event, gateway.Code, notification.Reference, notification.BatchId);

            return Unit.Value;
        }

        var account = await accounts.GetByTenantAsync(payout.Tenant, cancellationToken);
        var credentials = account is null ? null : await credentialsResolver.ForAccountAsync(account, cancellationToken);

        if (credentials is null || !string.Equals(credentials.Provider, gateway.Code, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Payouts event {Event} from {Provider} for payout {PayoutId} of tenant {Tenant} discarded: the account has no payouts credentials of that gateway to verify it.", notification.Event, gateway.Code, payout.Id, payout.Tenant);

            return Unit.Value;
        }

        if (!gateway.IsAuthenticPayoutEvent(request.Body, request.Checksum, credentials))
        {
            logger.LogWarning("Payouts event {Event} from {Provider} for payout {PayoutId} of tenant {Tenant} discarded: its signature does not match the account's payouts events secret.", notification.Event, gateway.Code, payout.Id, payout.Tenant);

            return Unit.Value;
        }

        logger.LogInformation("Payouts event {Event} from {Provider} for payout {PayoutId} of tenant {Tenant} verified: status {Status}, transaction {TransactionId}.", notification.Event, gateway.Code, payout.Id, payout.Tenant, notification.Status, notification.TransactionId);

        return Unit.Value;
    }

    private async Task<PayoutAggregate?> FindPayoutAsync(string gateway, ProviderPayoutNotification notification, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(notification.Reference, out var payoutId))
        {
            var byReference = await payouts.FindAsync<PayoutAggregate>(payoutId, cancellationToken);

            if (byReference is not null && string.Equals(byReference.Provider, gateway, StringComparison.OrdinalIgnoreCase))
            {
                return byReference;
            }
        }

        if (string.IsNullOrWhiteSpace(notification.BatchId))
        {
            return null;
        }

        return await payouts.FindByProviderBatchIdAsync(gateway, notification.BatchId, cancellationToken);
    }
}
