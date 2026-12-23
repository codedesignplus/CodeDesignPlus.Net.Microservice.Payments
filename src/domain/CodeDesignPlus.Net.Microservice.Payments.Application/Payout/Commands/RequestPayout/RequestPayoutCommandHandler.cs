using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.RequestPayout;

/// <summary>
/// Pays a third party out of the tenant's collection account: quotes it, registers it and sends it to the gateway as a
/// batch of one transaction. The gateway's event (or the reconciliation job) closes it.
/// </summary>
/// <remarks>
/// <para>
/// A repeated request with the same id answers the payout already registered instead of creating another: the caller may
/// retry after a timeout without paying twice. A payout registered but not sent (the gateway was down) is sent by the
/// retry or by the reconciliation job.
/// </para>
/// <para>
/// What the gateway cannot pay now —payouts not connected, a beneficiary that cannot receive, below the minimum, the
/// source account or the daily limit short— is answered as a rejection and creates nothing, neither here nor at the
/// gateway (pendings/660, B2.2; rule 82).
/// </para>
/// <para>
/// A withdrawal of the balance (<see cref="PayoutPurpose.Withdrawal"/>) reaches only one of the organization's own accounts
/// (<see cref="BeneficiaryAggregate.IsOwnAccount"/>): whoever orders it needs no approval, so the money must stay the
/// organization's (pendings/660, B3.1).
/// </para>
/// </remarks>
public class RequestPayoutCommandHandler(IPayoutRepository repository, IPayoutConnections connections, IBeneficiaryRepository beneficiaries, IPayoutQuoter quoter, IPayoutSubmitter submitter, IPubSub pubsub, ILogger<RequestPayoutCommandHandler> logger) : ICommandHandler<RequestPayoutCommand, PayoutRequestResult>
{
    public async ValueTask<PayoutRequestResult> Handle(RequestPayoutCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var existing = await repository.FindAsync<PayoutAggregate>(request.Id, cancellationToken);

        if (existing is not null)
        {
            ApplicationGuard.IsTrue(existing.Tenant != request.Tenant, Errors.PayoutNotFound);

            return await ResumeAsync(existing, cancellationToken);
        }

        var connection = await connections.FindAsync(request.Tenant, cancellationToken);

        if (connection is null)
        {
            return Rejected(PayoutRejection.PayoutsNotConnected, Errors.PayoutsAreNotEnabled);
        }

        var beneficiary = await beneficiaries.FindAsync<BeneficiaryAggregate>(request.BeneficiaryId, request.Tenant, cancellationToken);

        if (beneficiary is null || beneficiary.Tenant != request.Tenant)
        {
            return Rejected(PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryNotFound);
        }

        if (request.Purpose == PayoutPurpose.Withdrawal && !beneficiary.IsOwnAccount)
        {
            return Rejected(PayoutRejection.InvalidRequest, Errors.WithdrawalBeneficiaryIsNotOwnAccount);
        }

        var quote = await quoter.QuoteAsync(connection, request.Amount, beneficiary, cancellationToken);

        if (quote.Rejection != PayoutRejection.None)
        {
            logger.LogInformation("Payout {PayoutId} of tenant {Tenant} rejected before reaching the gateway: {Rejection}.", request.Id, request.Tenant, quote.Rejection);

            return Rejected(quote.Rejection, quote.Error ?? Errors.InvalidRequest);
        }

        var payout = PayoutAggregate.Request(request.Id, request.Tenant, request.Module, request.ReferenceId, request.Purpose, request.BeneficiaryId, request.Amount, request.Description, request.RequestedBy);

        var created = await repository.CreateIfAbsentAsync(payout, cancellationToken);

        if (!created)
        {
            logger.LogInformation("Payout {PayoutId} was already requested by a concurrent call.", request.Id);

            var stored = await repository.FindAsync<PayoutAggregate>(request.Id, cancellationToken);

            return Accepted(stored!);
        }

        await pubsub.PublishAsync(payout.GetAndClearEvents(), cancellationToken);

        var sent = await submitter.SubmitAsync(payout, connection, cancellationToken);

        return Accepted(sent);
    }

    /// <summary>
    /// A payout already registered: sends it if it was left unsent and answers how it is.
    /// </summary>
    private async Task<PayoutRequestResult> ResumeAsync(PayoutAggregate payout, CancellationToken cancellationToken)
    {
        if (payout.Status != PayoutStatus.Requested)
        {
            return Accepted(payout);
        }

        var connection = await connections.FindAsync(payout.Tenant, cancellationToken);

        if (connection is null)
        {
            return Accepted(payout);
        }

        return Accepted(await submitter.SubmitAsync(payout, connection, cancellationToken));
    }

    private static PayoutRequestResult Accepted(PayoutAggregate payout) => new(PayoutDto.From(payout), PayoutRejection.None, null);

    private static PayoutRequestResult Rejected(PayoutRejection rejection, CodeDesignPlus.Net.Exceptions.Error error) => new(null, rejection, error);
}
