using CodeDesignPlus.Net.Hangfire.Abstractions;
using CodeDesignPlus.Net.Hangfire.Abstractions.Attributes;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ReconcilePayouts;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.AsyncWorker.Jobs;

/// <summary>
/// Every five minutes, asks the gateways about the payouts still open: the safety net of their events.
/// </summary>
[RecurringJobOptions("*/5 * * * *", jobId: "reconcile-payouts-job")]
public class ReconcilePayoutsJob(IMediator mediator, ILogger<ReconcilePayoutsJob> logger) : IRecurrentJob
{
    /// <summary>
    /// Runs the reconciliation.
    /// </summary>
    /// <param name="cancellationToken">The Hangfire cancellation token.</param>
    /// <returns>A task.</returns>
    [DisableConcurrentExecution(timeoutInSeconds: 5 * 60)]
    public async Task ExecuteAsync(IJobCancellationToken cancellationToken)
    {
        logger.LogInformation("ReconcilePayoutsJob: asking the gateways about the open payouts.");

        await mediator.Send(new ReconcilePayoutsCommand(), cancellationToken.ShutdownToken);
    }
}
