namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

public class MerchantAccountRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<MerchantAccountRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IMerchantAccountRepository
{
    /// <inheritdoc/>
    public async Task<MerchantAccountAggregate?> GetByTenantAsync(Guid tenant, CancellationToken cancellationToken)
    {
        var filter = Builders<MerchantAccountAggregate>.Filter.Eq(x => x.Id, MerchantAccountAggregate.IdFor(tenant));

        return await GetCollection<MerchantAccountAggregate>().Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<MerchantAccountAggregate>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<MerchantAccountAggregate>.Filter.Eq(x => x.Status, MerchantAccountStatus.Active)
            & Builders<MerchantAccountAggregate>.Filter.Eq(x => x.IsActive, true);

        return await GetCollection<MerchantAccountAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> AnyConnectedToAsync(string gateway, string country, CancellationToken cancellationToken)
    {
        var filter = Builders<MerchantAccountAggregate>.Filter.Eq(x => x.Provider, gateway)
            & Builders<MerchantAccountAggregate>.Filter.Eq(x => x.Country, country)
            & Builders<MerchantAccountAggregate>.Filter.In(x => x.Status, [MerchantAccountStatus.Active, MerchantAccountStatus.Invalid]);

        return await GetCollection<MerchantAccountAggregate>().Find(filter).Limit(1).AnyAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<MerchantAccountAggregate>> GetSnapshotPageAsync(Guid? tenant, int page, int pageSize, CancellationToken cancellationToken)
    {
        var filter = tenant is { } id ? Builders<MerchantAccountAggregate>.Filter.Eq(x => x.Tenant, id) : Builders<MerchantAccountAggregate>.Filter.Empty;

        return GetCollection<MerchantAccountAggregate>()
            .Find(filter)
            .SortBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync(cancellationToken);
    }
}
