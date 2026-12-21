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
}
