using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;

/// <summary>
/// Records and announces every settlement a provider paid out of a tenant's merchant account (Kappali pendings/755).
/// </summary>
/// <remarks>
/// <para>
/// Money a tenant collects online stays in its merchant account until the provider transfers it to the tenant's bank: on
/// its own after a while, or when the tenant asks. The provider sends no event for it, so this run asks each connected
/// account for the settlements of <see cref="PaymentProvidersOptions.SettlementLookback"/> and, for every paid one not yet
/// recorded, reads which transactions it carried and what the provider kept of each.
/// </para>
/// <para>
/// Only the tenant's own payments of this service go into the settlement: a reference that is not a payment of this
/// service, or that is a payment of another tenant or of the platform's account, is money the books of the tenant never
/// saw. A settlement that carries none of them is not recorded, and the next run looks at it again (it costs one call).
/// </para>
/// <para>
/// A settlement is recorded once (<see cref="SettlementAggregate.IdFor"/>) and then announced. An account that fails does
/// not stop the rest, but the run throws at the end if any did, so the job panel shows it.
/// </para>
/// <para>
/// When the account pays its payouts out of the gateway's own wallet (<see cref="PayoutsSourceAccountKind.GatewayWallet"/>),
/// the collected money lands in that wallet and a settlement only moves it there from what the gateway is still settling: it is
/// recorded but not announced, because it is no transfer to the bank (Kappali pendings/660, B3.0). The provider does not say
/// it: the listing names the merchant's bank account either way, so it is decided by how the account is connected.
/// </para>
/// </remarks>
public class SyncSettlementsCommandHandler(IMerchantAccountRepository accounts, IPaymentRepository payments, ISettlementRepository settlements, IMerchantCredentialsResolver credentials, IPaymentProviderFactory providers, IPubSub pubsub, IOptions<PaymentProvidersOptions> options, ILogger<SyncSettlementsCommandHandler> logger) : ICommandHandler<SyncSettlementsCommand>
{
    /// <inheritdoc/>
    public async ValueTask<Unit> Handle(SyncSettlementsCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var now = SystemClock.Instance.GetCurrentInstant();
        var from = now.Minus(Duration.FromTimeSpan(options.Value.SettlementLookback));
        var until = now.Plus(Duration.FromDays(1));

        var recorded = 0;
        var failed = 0;

        foreach (var account in await AccountsAsync(request.Tenant, cancellationToken))
        {
            var provider = string.IsNullOrWhiteSpace(account.Provider) ? null : providers.FindSettlements(account.Provider);

            if (provider is null)
            {
                continue;
            }

            try
            {
                recorded += await SyncAccountAsync(account, provider, from, until, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;

                logger.LogError(exception, "The settlements of tenant {Tenant} could not be read from {Provider}.", account.Tenant, account.Provider);
            }
        }

        logger.LogInformation("Settlements between {From} and {Until}: {Recorded} recorded, {Failed} account(s) failed.", from, until, recorded, failed);

        if (failed > 0)
        {
            throw new InvalidOperationException($"The settlements of {failed} merchant account(s) could not be read.");
        }

        return Unit.Value;
    }

    private async Task<List<MerchantAccountAggregate>> AccountsAsync(Guid? tenant, CancellationToken cancellationToken)
    {
        if (tenant is null)
        {
            return await accounts.GetActiveAsync(cancellationToken);
        }

        var account = await accounts.GetByTenantAsync(tenant.Value, cancellationToken);

        return account is { Status: MerchantAccountStatus.Active, IsActive: true } ? [account] : [];
    }

    private async Task<int> SyncAccountAsync(MerchantAccountAggregate account, ISettlementProvider provider, Instant from, Instant until, CancellationToken cancellationToken)
    {
        var merchant = await credentials.ForAccountAsync(account, cancellationToken);

        if (merchant is null)
        {
            logger.LogWarning("The collection account of tenant {Tenant} has no keys; its settlements are not read.", account.Tenant);

            return 0;
        }

        var recorded = 0;

        foreach (var settlement in await provider.GetSettlementsAsync(merchant, from, until, cancellationToken))
        {
            if (!settlement.IsPaid || await settlements.ExistsAsync(SettlementAggregate.IdFor(account.Tenant, provider.Code, settlement.Id), cancellationToken))
            {
                continue;
            }

            if (await RecordAsync(account, provider, merchant, settlement, cancellationToken))
            {
                recorded++;
            }
        }

        return recorded;
    }

    private async Task<bool> RecordAsync(MerchantAccountAggregate account, ISettlementProvider provider, MerchantCredentials merchant, ProviderSettlement settlement, CancellationToken cancellationToken)
    {
        var content = await provider.GetContentAsync(merchant, settlement, cancellationToken);

        if (content is null)
        {
            logger.LogWarning("Settlement {Settlement} of tenant {Tenant} at {Provider} is paid, but none of its transactions was found.", settlement.Id, account.Tenant, provider.Code);

            return false;
        }

        var references = content.Transactions
            .Select(x => Guid.TryParse(x.Reference, out var id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToList();

        // Only the tenant's own payments: the merchant may also collect outside this service, or sell the platform's
        // licenses with the same keys.
        var own = (await payments.GetByIdsAsync(references, cancellationToken))
            .Where(x => x.Tenant == account.Tenant && !x.PlatformAccount)
            .ToDictionary(x => x.Id);

        var settled = new List<SettledPayment>();

        foreach (var transaction in content.Transactions)
        {
            if (!Guid.TryParse(transaction.Reference, out var paymentId) || !own.TryGetValue(paymentId, out var payment) || settled.Exists(x => x.PaymentId == paymentId))
            {
                continue;
            }

            var breakdown = await provider.GetBreakdownAsync(merchant, transaction.TransactionId, cancellationToken);

            settled.Add(new SettledPayment(payment.Id, transaction.TransactionId, payment.Module, payment.ReferenceId, breakdown.Gross, breakdown.Fee, breakdown.FeeTax, breakdown.Net));
        }

        if (settled.Count == 0)
        {
            logger.LogInformation("Settlement {Settlement} of tenant {Tenant} at {Provider} carried no payment of this service.", settlement.Id, account.Tenant, provider.Code);

            return false;
        }

        var keptInWallet = account.PayoutsSourceAccount?.Kind == PayoutsSourceAccountKind.GatewayWallet;

        var aggregate = keptInWallet
            ? SettlementAggregate.RecordKeptInGatewayWallet(account.Tenant, provider.Code, settlement.Id, settlement.PaidAt, content.Amount, settlement.BankAccountType, settlement.BankAccountLast4, settled)
            : SettlementAggregate.RecordPaidOut(account.Tenant, provider.Code, settlement.Id, settlement.PaidAt, content.Amount, settlement.BankAccountType, settlement.BankAccountLast4, settled);

        // Saved before it is announced (rule 23): a second run finds it and does not announce it twice.
        if (!await settlements.CreateIfAbsentAsync(aggregate, cancellationToken))
        {
            return false;
        }

        await pubsub.PublishAsync(aggregate.GetAndClearEvents(), cancellationToken);

        logger.LogInformation("Settlement {Settlement} of tenant {Tenant} at {Provider} recorded ({Destination}): {Amount} {Currency}, {Payments} payment(s).", settlement.Id, account.Tenant, provider.Code, aggregate.Destination, content.Amount.Amount, content.Amount.Currency, settled.Count);

        return true;
    }
}
