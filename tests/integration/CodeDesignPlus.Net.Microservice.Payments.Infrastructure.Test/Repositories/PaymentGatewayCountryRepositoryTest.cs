using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Helpers;
using CodeDesignPlus.Net.Mongo.Extensions;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Repositories;

/// <summary>
/// The catalog of gateways against a real Mongo (pendings/792): an entry is created once, reads back with its terms, and
/// a removed one no longer applies nor comes back.
/// </summary>
[Collection(MongoContainerFixture.Collection)]
public class PaymentGatewayCountryRepositoryTest
{
    private readonly IPaymentGatewayCountryRepository repository;

    public PaymentGatewayCountryRepositoryTest(MongoContainerFixture fixture)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mongo:Enable"] = "true",
                ["Mongo:ConnectionString"] = fixture.ConnectionString,
                ["Mongo:Database"] = $"db-ms-payments-{Guid.NewGuid():N}",
                ["Mongo:RegisterHealthCheck"] = "false",
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddMongo<Startup>(configuration);

        this.repository = services.BuildServiceProvider().GetRequiredService<IPaymentGatewayCountryRepository>();
    }

    [Fact]
    public async Task GetByGatewayAndCountryAsync_StoredEntry_ReadsBackItsTerms()
    {
        // Arrange
        await repository.CreateIfAbsentAsync(Wompi(), CancellationToken.None);

        // Act
        var entry = Assert.Single(await repository.GetByGatewayAndCountryAsync("Wompi", "co", CancellationToken.None));

        // Assert
        Assert.Equal((265, "BANCOLOMBIA_QR", 150_000L, 184_900L), (entry.CollectFees.Default.RateBasisPoints, entry.CollectFees.ByPaymentMethod!.Single().PaymentMethodType, entry.MinimumCollectAmount.Amount, entry.PayoutFee!.FixedAmount.Amount));
    }

    [Fact]
    public async Task CreateIfAbsentAsync_SameIdTwice_CreatesItOnce()
    {
        // Act
        var created = (await repository.CreateIfAbsentAsync(Wompi(), CancellationToken.None), await repository.CreateIfAbsentAsync(Wompi(), CancellationToken.None));

        // Assert
        Assert.Equal((true, false), created);
    }

    [Fact]
    public async Task CreateIfAbsentAsync_EntryTheSuperAdminRemoved_DoesNotComeBack()
    {
        // Arrange
        var entry = Wompi();
        await repository.CreateIfAbsentAsync(entry, CancellationToken.None);
        entry.Delete(Guid.NewGuid());
        await repository.UpdateAsync(entry, CancellationToken.None);

        // Act
        var created = await repository.CreateIfAbsentAsync(Wompi(), CancellationToken.None);

        // Assert
        Assert.Equal((false, 0), (created, (await repository.GetOfferedByCountryAsync("CO", CancellationToken.None)).Count));
    }

    private static PaymentGatewayCountryAggregate Wompi() => PaymentGatewayCountryAggregate.Create(
        PaymentGatewayCountryAggregate.IdFor("Wompi", "CO", "COP"),
        "Wompi",
        "CO",
        "COP",
        new PaymentGatewayCountryTerms(
            true,
            ProviderFeeSchedule.Create(ProviderFeeRate.Create(265, Money.FromLong(70_000L, "COP"), 1900), [new PaymentMethodFeeRate("BANCOLOMBIA_QR", ProviderFeeRate.Create(100, Money.FromLong(0, "COP"), 1900))]),
            ProviderFeeRate.Create(40, Money.FromLong(184_900L, "COP"), 1900),
            Money.FromLong(150_000L, "COP"),
            Money.FromLong(100L, "COP"),
            null),
        Guid.NewGuid());
}
