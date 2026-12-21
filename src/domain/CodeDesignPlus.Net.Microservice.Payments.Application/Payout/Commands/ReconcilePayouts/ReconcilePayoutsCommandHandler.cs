using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ReconcilePayouts;

/// <summary>
/// Asks the gateways about the payouts still open.
/// </summary>
/// <remarks>
/// Accepts both paths a gateway may take: a batch that waits for an approver on its panel (it stays awaiting approval
/// and is asked again on the next pass) and one that pays at once. A requested payout the gateway never received —the
/// call failed— is sent here, with its id as the idempotency key (pendings/660, B2.3).
/// </remarks>
public class ReconcilePayoutsCommandHandler(IPayoutRepository repository, IPayoutConnections connections, IPayoutSubmitter submitter, IOptions<PaymentProvidersOptions> options, ILogger<ReconcilePayoutsCommandHandler> logger) : ICommandHandler<ReconcilePayoutsCommand>
{
    public async ValueTask<Unit> Handle(ReconcilePayoutsCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var cutoff = SystemClock.Instance.GetCurrentInstant().Minus(Duration.FromTimeSpan(options.Value.ReconciliationMinimumAge));

        var open = await repository.GetOpenOlderThanAsync(cutoff, options.Value.ReconciliationBatchSize, cancellationToken);

        var closed = 0;
        var failed = 0;

        foreach (var payout in open)
        {
            try
            {
                var connection = await connections.FindAsync(payout.Tenant, cancellationToken);

                if (connection is null)
                {
                    logger.LogWarning("Payout {PayoutId} of tenant {Tenant} is {Status} but the tenant no longer has payouts connected.", payout.Id, payout.Tenant, payout.Status);

                    continue;
                }

                var updated = payout.Status == PayoutStatus.Requested
                    ? await submitter.SubmitAsync(payout, connection, cancellationToken)
                    : await submitter.RefreshAsync(payout, connection, cancellationToken);

                if (!updated.IsOpen)
                {
                    closed++;
                }
            }
            catch (Exception exception)
            {
                failed++;

                logger.LogError(exception, "Payout {PayoutId} of tenant {Tenant} could not be reconciled.", payout.Id, payout.Tenant);
            }
        }

        logger.LogInformation("Reconciliation of open payouts before {Cutoff}: {Checked} checked, {Closed} closed, {Failed} failed.", cutoff, open.Count, closed, failed);

        if (failed > 0)
        {
            throw new InvalidOperationException($"{failed} open payout(s) could not be reconciled.");
        }

        return Unit.Value;
    }
}
