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
}
