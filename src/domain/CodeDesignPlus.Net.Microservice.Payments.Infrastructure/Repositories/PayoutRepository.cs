namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

public class PayoutRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<PayoutRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IPayoutRepository
{
    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(PayoutAggregate payout, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(payout, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<PayoutAggregate?> FindByProviderBatchIdAsync(string provider, string batchId, CancellationToken cancellationToken)
    {
        var filter = Builders<PayoutAggregate>.Filter.Eq(x => x.Provider, provider)
            & Builders<PayoutAggregate>.Filter.Eq(x => x.ProviderBatchId, batchId);

        return await GetCollection<PayoutAggregate>().Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<PayoutAggregate>> GetOpenOlderThanAsync(Instant cutoff, int limit, CancellationToken cancellationToken)
    {
        // The open states are listed, not the closed ones: a new state does not enter the sweep by omission.
        var open = new[] { PayoutStatus.Requested, PayoutStatus.AwaitingApproval, PayoutStatus.Processing };

        var filter = Builders<PayoutAggregate>.Filter.In(x => x.Status, open)
            & Builders<PayoutAggregate>.Filter.Lt(x => x.CreatedAt, cutoff);

        return await GetCollection<PayoutAggregate>()
            .Find(filter)
            .SortBy(x => x.CreatedAt)
            .Limit(limit)
            .ToListAsync(cancellationToken);
    }
}
