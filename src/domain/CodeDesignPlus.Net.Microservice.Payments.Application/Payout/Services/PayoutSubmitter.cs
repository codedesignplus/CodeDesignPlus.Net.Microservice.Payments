using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

/// <summary>
/// Sends a requested payout to the gateway and keeps it in step with what the gateway says of it.
/// </summary>
public interface IPayoutSubmitter
{
    /// <summary>
    /// Sends the payout, if it was not sent yet, and reads its state right after: the gateway may leave it waiting for an
    /// approver on its panel or pay it at once.
    /// </summary>
    /// <param name="payout">The payout, already stored.</param>
    /// <param name="connection">The tenant's connection.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payout as it was stored.</returns>
    /// <exception cref="CodeDesignPlus.Net.Exceptions.CodeDesignPlusException">When the gateway or the Vault cannot be reached: the payout stays requested and a retry or the reconciliation job sends it.</exception>
    Task<PayoutAggregate> SubmitAsync(PayoutAggregate payout, PayoutConnection connection, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the state of a sent payout at the gateway and applies it, publishing the outcome once.
    /// </summary>
    /// <param name="payout">The payout.</param>
    /// <param name="connection">The tenant's connection.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payout as it was stored.</returns>
    Task<PayoutAggregate> RefreshAsync(PayoutAggregate payout, PayoutConnection connection, CancellationToken cancellationToken);
}

/// <summary>
/// Sends a requested payout to the gateway and keeps it in step with what the gateway says of it.
/// </summary>
/// <remarks>
/// The id of the payout is the idempotency key of the batch: a retry after a timeout does not pay twice. Every write goes
/// through <c>UpdateWithRetryAsync</c> and the events are published after the write (rule 59): the webhook, the request
/// and the reconciliation job may touch the same payout at once.
/// </remarks>
public sealed class PayoutSubmitter(IPayoutRepository repository, IBeneficiaryRepository beneficiaries, IBeneficiaryAccountNumbers accountNumbers, IGatewayBanks gatewayBanks, IPubSub pubsub, ILogger<PayoutSubmitter> logger) : IPayoutSubmitter
{
    /// <inheritdoc/>
    public async Task<PayoutAggregate> SubmitAsync(PayoutAggregate payout, PayoutConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payout);
        ArgumentNullException.ThrowIfNull(connection);

        if (payout.SubmittedAt is not null || payout.Status != PayoutStatus.Requested)
        {
            return payout;
        }

        var beneficiary = await beneficiaries.FindAsync<BeneficiaryAggregate>(payout.BeneficiaryId, payout.Tenant, cancellationToken);

        if (beneficiary is null || !beneficiary.IsActive)
        {
            return await ApplyAsync(payout.Id, x => x.FailOnSubmission("The beneficiary is no longer active."), cancellationToken);
        }

        // The beneficiary keeps the clearing code of the catalog; the gateway takes its own id (pendings/809).
        var bank = await gatewayBanks.FindAsync(connection, beneficiary.BankCode, cancellationToken);

        if (bank is null)
        {
            return await ApplyAsync(payout.Id, x => x.FailOnSubmission("The gateway does not pay to the bank of the beneficiary."), cancellationToken);
        }

        var accountNumber = await accountNumbers.OpenAsync(payout.Tenant, beneficiary.SealedAccountNumber, cancellationToken);

        var order = new PayoutOrder(payout.Id, payout.Amount, new PayoutBeneficiaryAccount(beneficiary.DocumentType, beneficiary.DocumentNumber, bank.Id, beneficiary.AccountType, accountNumber, beneficiary.HolderName, beneficiary.IsLegalEntity, beneficiary.Email));

        var submission = await connection.Gateway.SubmitAsync(order, connection.Credentials, cancellationToken);

        if (!submission.Accepted)
        {
            logger.LogWarning("Payout {PayoutId} of tenant {Tenant} was refused by {Provider}: {Reason}", payout.Id, payout.Tenant, connection.Gateway.Code, submission.RejectionReason);

            return await ApplyAsync(payout.Id, x => x.FailOnSubmission(submission.RejectionReason), cancellationToken);
        }

        var submitted = await ApplyAsync(payout.Id, x => x.MarkSubmitted(connection.Gateway.Code, submission.BatchId!), cancellationToken);

        try
        {
            return await RefreshAsync(submitted, connection, cancellationToken);
        }
        catch (Exception exception)
        {
            // The batch exists: its event or the reconciliation job will tell how it went.
            logger.LogWarning(exception, "Payout {PayoutId} was sent to {Provider} as batch {BatchId} but its state could not be read yet.", payout.Id, connection.Gateway.Code, submission.BatchId);

            return submitted;
        }
    }

    /// <inheritdoc/>
    public async Task<PayoutAggregate> RefreshAsync(PayoutAggregate payout, PayoutConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payout);
        ArgumentNullException.ThrowIfNull(connection);

        if (!payout.IsOpen || string.IsNullOrWhiteSpace(payout.ProviderBatchId))
        {
            return payout;
        }

        var state = await connection.Gateway.GetPayoutStateAsync(connection.Credentials, payout.ProviderBatchId, payout.Amount.Currency, cancellationToken);

        return await ApplyAsync(payout.Id, x => x.ApplyProviderState(state), cancellationToken);
    }

    private async Task<PayoutAggregate> ApplyAsync(Guid payoutId, Func<PayoutAggregate, bool> change, CancellationToken cancellationToken)
    {
        PayoutAggregate? written = null;

        await repository.UpdateWithRetryAsync(
            async () => (await repository.FindAsync<PayoutAggregate>(payoutId, cancellationToken))!,
            payout =>
            {
                written = payout;

                return change(payout);
            },
            cancellationToken);

        var events = written!.GetAndClearEvents();

        if (events.Count > 0)
        {
            await pubsub.PublishAsync(events, cancellationToken);
        }

        return written;
    }
}
