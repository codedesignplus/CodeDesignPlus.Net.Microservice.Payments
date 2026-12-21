namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

public interface IDisbursementRepository : IRepositoryBase
{
    Task<List<DisbursementAggregate>> GetByPaymentIdAsync(Guid paymentId, Guid tenant, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new disbursement unless one with its id already exists.
    /// </summary>
    /// <param name="disbursement">The disbursement to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when a concurrent request with the same reference already saved it.</returns>
    Task<bool> CreateIfAbsentAsync(DisbursementAggregate disbursement, CancellationToken cancellationToken);
}
