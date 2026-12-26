using CodeDesignPlus.Net.Core.Abstractions.Snapshots;
using CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;

namespace CodeDesignPlus.Net.Microservice.Payments.AsyncWorker.Snapshots;

/// <summary>
/// Answers the snapshot of the collection accounts that the copies of other microservices ask for at start-up (Kappali
/// pendings/340). The SDK discovers it in this assembly.
/// </summary>
/// <param name="repository">The collection accounts.</param>
public class MerchantAccountSnapshotSource(IMerchantAccountRepository repository) : ISnapshotSource<MerchantAccountSnapshotDomainEvent>
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<MerchantAccountSnapshotDomainEvent>> GetPageAsync(Guid? tenant, int page, int pageSize, CancellationToken cancellationToken) =>
        [.. (await repository.GetSnapshotPageAsync(tenant, page, pageSize, cancellationToken)).Select(account => account.TakeSnapshot())];
}
