namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Repositories;

/// <summary>
/// The catalog of gateways by country and currency (pendings/792). It belongs to the platform, not to a tenant.
/// </summary>
public class PaymentGatewayCountryRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<PaymentGatewayCountryRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IPaymentGatewayCountryRepository
{
    /// <inheritdoc/>
    public Task<List<PaymentGatewayCountryAggregate>> GetByGatewayAndCountryAsync(string gateway, string country, CancellationToken cancellationToken)
    {
        var filter = Live()
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.Gateway, gateway)
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.Country, country.Trim().ToUpperInvariant());

        return GetCollection<PaymentGatewayCountryAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<PaymentGatewayCountryAggregate>> GetByGatewayAndCurrencyAsync(string gateway, string currency, CancellationToken cancellationToken)
    {
        var filter = Live()
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.Gateway, gateway)
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.Currency, currency.Trim().ToUpperInvariant());

        return GetCollection<PaymentGatewayCountryAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<PaymentGatewayCountryAggregate>> GetOfferedByCountryAsync(string country, CancellationToken cancellationToken)
    {
        var filter = Live()
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.Country, country.Trim().ToUpperInvariant())
            & Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.IsOffered, true);

        return GetCollection<PaymentGatewayCountryAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> CreateIfAbsentAsync(PaymentGatewayCountryAggregate entry, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(entry, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    private static FilterDefinition<PaymentGatewayCountryAggregate> Live() => Builders<PaymentGatewayCountryAggregate>.Filter.Eq(x => x.IsDeleted, false);
}
