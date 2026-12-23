namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

public class SettlementRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<SettlementRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), ISettlementRepository
{
    /// <inheritdoc/>
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        var filter = Builders<SettlementAggregate>.Filter.Eq(x => x.Id, id);

        return await GetCollection<SettlementAggregate>().Find(filter).AnyAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(SettlementAggregate settlement, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(settlement, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<HashSet<Guid>> GetSettledPaymentIdsAsync(Guid tenant, IReadOnlyCollection<Guid> paymentIds, CancellationToken cancellationToken)
    {
        if (paymentIds.Count == 0)
        {
            return [];
        }

        var filter = Builders<SettlementAggregate>.Filter.Eq(x => x.Tenant, tenant)
            & Builders<SettlementAggregate>.Filter.ElemMatch(x => x.Payments, Builders<Domain.ValueObjects.SettledPayment>.Filter.In(x => x.PaymentId, paymentIds));

        var settlements = await GetCollection<SettlementAggregate>().Find(filter).ToListAsync(cancellationToken);

        return [.. settlements.SelectMany(x => x.Payments).Select(x => x.PaymentId).Where(paymentIds.Contains)];
    }
}
