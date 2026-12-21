namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

/// <summary>
/// Payments to third parties.
/// </summary>
public interface IPayoutRepository : IRepositoryBase
{
    /// <summary>
    /// Saves a new payout unless one with its id already exists.
    /// </summary>
    /// <param name="payout">The payout to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when a previous request with the same id already saved it.</returns>
    Task<bool> CreateIfAbsentAsync(PayoutAggregate payout, CancellationToken cancellationToken);

    /// <summary>
    /// The payout a gateway knows by the id of its batch.
    /// </summary>
    /// <param name="provider">Code of the gateway.</param>
    /// <param name="batchId">Id the gateway gave the batch of the payout.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payout, or null when none has that batch.</returns>
    Task<PayoutAggregate?> FindByProviderBatchIdAsync(string provider, string batchId, CancellationToken cancellationToken);

    /// <summary>
    /// The payouts still open (requested, waiting for an approver or moving) created before an instant, oldest first.
    /// </summary>
    /// <param name="cutoff">Only the ones created before it: the gateway's event usually closes them first.</param>
    /// <param name="limit">How many at most.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The open payouts.</returns>
    Task<List<PayoutAggregate>> GetOpenOlderThanAsync(Instant cutoff, int limit, CancellationToken cancellationToken);
}
