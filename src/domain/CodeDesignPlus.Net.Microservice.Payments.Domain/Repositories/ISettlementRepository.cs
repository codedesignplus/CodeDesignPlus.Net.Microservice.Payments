namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;

/// <summary>
/// Settlements the providers paid out of the tenants' merchant accounts.
/// </summary>
public interface ISettlementRepository : IRepositoryBase
{
    /// <summary>
    /// Whether a settlement was already recorded.
    /// </summary>
    /// <param name="id">Its deterministic id (<see cref="SettlementAggregate.IdFor"/>).</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> when it was recorded.</returns>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new settlement unless one with its id already exists.
    /// </summary>
    /// <param name="settlement">The settlement.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>false</c> when it was already saved.</returns>
    Task<bool> CreateIfAbsentAsync(SettlementAggregate settlement, CancellationToken cancellationToken);
}
