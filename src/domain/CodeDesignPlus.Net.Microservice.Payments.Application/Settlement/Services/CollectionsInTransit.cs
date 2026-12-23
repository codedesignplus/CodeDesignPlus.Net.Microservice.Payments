using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Services;

/// <summary>
/// What the gateway captured for a tenant and has not yet moved into its account (Kappali pendings/660).
/// </summary>
public interface ICollectionsInTransit
{
    /// <summary>
    /// The net of the tenant's collections that are in no settlement the gateway paid.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="currency">The currency to add them up in: the tenant's.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The net in transit; null when the tenant has no gateway or its settlements could not be read.</returns>
    Task<Money?> OfAsync(Guid tenant, string currency, CancellationToken cancellationToken);
}

/// <summary>
/// What the gateway captured for a tenant and has not yet moved into its account (Kappali pendings/660).
/// </summary>
/// <remarks>
/// <para>
/// A gateway keeps what it collects apart until it settles it, and only then does the money reach the account a payout leaves
/// from. Whoever compares that account with its books needs to know what is still apart: the books recorded each collection
/// when it was captured. The net of each one is what was captured minus the gateway's fee and its tax, the same the books keep.
/// </para>
/// <para>
/// The tenant's settlements are read first: the daily run may not have seen the one the gateway paid an hour ago, and its
/// payments would count as in transit while the money is already in the account. If they cannot be read, the answer is unknown,
/// never a guess. Only payments created within the settlement lookback are considered: one older than that still unsettled is
/// an anomaly, and leaving it out makes the comparison show it.
/// </para>
/// </remarks>
public sealed class CollectionsInTransit(IMerchantAccountRepository accounts, IPaymentRepository payments, ISettlementRepository settlements, IMediator mediator, IOptions<PaymentProvidersOptions> options, ILogger<CollectionsInTransit> logger) : ICollectionsInTransit
{
    /// <inheritdoc/>
    public async Task<Money?> OfAsync(Guid tenant, string currency, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByTenantAsync(tenant, cancellationToken);

        if (account is null || string.IsNullOrWhiteSpace(account.Provider))
        {
            return null;
        }

        try
        {
            await mediator.Send(new SyncSettlementsCommand(tenant), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The settlements of tenant {Tenant} could not be read; its collections in transit are unknown.", tenant);

            return null;
        }

        var since = SystemClock.Instance.GetCurrentInstant().Minus(Duration.FromTimeSpan(options.Value.SettlementLookback));
        var captured = (await payments.GetCapturedSinceAsync(tenant, account.Provider, since, cancellationToken))
            .Where(x => string.Equals((x.CapturedAmount ?? x.Total).Currency, currency, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var settled = await settlements.GetSettledPaymentIdsAsync(tenant, [.. captured.Select(x => x.Id)], cancellationToken);

        var net = captured
            .Where(x => !settled.Contains(x.Id))
            .Sum(x => (x.CapturedAmount ?? x.Total).Amount - (x.ProviderFee?.Amount ?? 0L) - (x.ProviderFeeTax?.Amount ?? 0L));

        return Money.FromLong(net, currency);
    }
}
