namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

/// <summary>
/// The catalog of banks by country (pendings/809). It belongs to the platform, not to a tenant.
/// </summary>
public class BankRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<BankRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IBankRepository
{
    /// <inheritdoc/>
    public async Task<BanksAggregate?> FindByCodeAsync(string country, string code, CancellationToken cancellationToken)
    {
        var filter = Builders<BanksAggregate>.Filter.Eq(x => x.Country, country.Trim().ToUpperInvariant())
            & Builders<BanksAggregate>.Filter.Eq(x => x.Code, code.Trim());

        return await GetCollection<BanksAggregate>().Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<BanksAggregate>> GetActiveByCountryAsync(string country, CancellationToken cancellationToken)
    {
        var filter = Builders<BanksAggregate>.Filter.Eq(x => x.Country, country.Trim().ToUpperInvariant())
            & Builders<BanksAggregate>.Filter.Eq(x => x.IsActive, true);

        return GetCollection<BanksAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(BanksAggregate bank, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(bank, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }
}
