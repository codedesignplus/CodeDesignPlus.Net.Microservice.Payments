using CodeDesignPlus.Net.Exceptions.Guards;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

public class PaymentRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<PaymentRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IPaymentRepository
{
    /// <inheritdoc/>
    public async Task<List<PaymentAggregate>> GetInProgressOlderThanAsync(Instant cutoff, int limit, CancellationToken cancellationToken)
    {
        var collection = GetCollection<PaymentAggregate>();

        // `In` sobre los dos estados en curso, y no dos `Ne` sobre los resueltos: con `Ne` cualquier estado
        // nuevo que se anadiera al enum entraria en el barrido por omision, y lo que hay que enumerar es lo
        // que se cierra, no lo que se salva.
        var inProgress = new[] { PaymentStatus.Initiated, PaymentStatus.Pending, PaymentStatus.AwaitingRetry };

        var filter = Builders<PaymentAggregate>.Filter.In(x => x.Status, inProgress)
            & Builders<PaymentAggregate>.Filter.Lt(x => x.CreatedAt, cutoff)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.IsActive, true);

        // Del mas viejo primero: si el barrido se corta por el limite, la siguiente pasada sigue por donde
        // iba en vez de volver a mirar los mismos.
        return await collection
            .Find(filter)
            .SortBy(x => x.CreatedAt)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<PaymentAggregate>> GetRetryWindowsEndedAsync(Instant now, int limit, CancellationToken cancellationToken)
    {
        var filter = Builders<PaymentAggregate>.Filter.Eq(x => x.Status, PaymentStatus.AwaitingRetry)
            & Builders<PaymentAggregate>.Filter.Lte(x => x.RetryWindowEndsAt, now)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.IsActive, true);

        return await GetCollection<PaymentAggregate>()
            .Find(filter)
            .SortBy(x => x.RetryWindowEndsAt)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<long> DeleteByTenantKeepingLicensesAsync(Guid tenant, CancellationToken cancellationToken)
    {
        // Un tenant vacío es un fallo aguas arriba, nunca una orden de vaciar la colección.
        InfrastructureGuard.GuidIsEmpty(tenant, Errors.TenantToPurgeIsEmpty);

        var filter = Builders<PaymentAggregate>.Filter.Eq(x => x.Tenant, tenant)
            & Builders<PaymentAggregate>.Filter.Ne(x => x.Module, PaymentAggregate.LicensesModule);

        var result = await GetCollection<PaymentAggregate>().DeleteManyAsync(filter, cancellationToken);

        return result.DeletedCount;
    }

    /// <inheritdoc/>
    public async Task<PaymentAggregate?> FindByProviderTransactionAsync(string provider, string providerTransactionId, CancellationToken cancellationToken)
    {
        // Exact match on the code as it is stored: the payment keeps the provider's code as the adapter declares it, and a
        // case-insensitive comparison would need a collation, which DocumentDB does not have.
        var filter = Builders<PaymentAggregate>.Filter.Eq(x => x.ProviderTransactionId, providerTransactionId)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.Provider, provider);

        return await GetCollection<PaymentAggregate>().Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<PaymentAggregate>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var filter = Builders<PaymentAggregate>.Filter.In(x => x.Id, ids);

        return await GetCollection<PaymentAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<PaymentAggregate>> GetCapturedSinceAsync(Guid tenant, string provider, Instant since, CancellationToken cancellationToken)
    {
        var filter = Builders<PaymentAggregate>.Filter.Eq(x => x.Tenant, tenant)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.Provider, provider)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.Status, PaymentStatus.Succeeded)
            & Builders<PaymentAggregate>.Filter.Eq(x => x.PlatformAccount, false)
            & Builders<PaymentAggregate>.Filter.Gte(x => x.CreatedAt, since);

        return await GetCollection<PaymentAggregate>().Find(filter).ToListAsync(cancellationToken);
    }
}
