using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Helpers;
using CodeDesignPlus.Net.Mongo.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Repositories;

/// <summary>
/// The collection account against a real Mongo: one per tenant however many deliveries create it at once, and it
/// reads back as it was saved.
/// </summary>
[Collection(MongoContainerFixture.Collection)]
public class MerchantAccountRepositoryTest
{
    private readonly IMerchantAccountRepository repository;

    public MerchantAccountRepositoryTest(MongoContainerFixture fixture)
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

        this.repository = services.BuildServiceProvider().GetRequiredService<IMerchantAccountRepository>();
    }

    [Fact]
    public async Task UpdateWithRetryAsync_TwoDeliveriesCreateAtOnce_LeavesASingleAccount()
    {
        // Arrange
        var tenant = Guid.NewGuid();

        Task<bool> Create() => repository.UpdateWithRetryAsync(async () => await repository.GetByTenantAsync(tenant, CancellationToken.None) ?? MerchantAccountAggregate.CreatePending(tenant, "CO", Guid.NewGuid()), account =>
        {
            if (account.Version > 0)
            {
                return false;
            }

            return true;
        }, CancellationToken.None);

        // Act
        var results = await Task.WhenAll(Create(), Create());

        // Assert
        Assert.Single(results, written => written);
    }

    /// <summary>
    /// A copy of another microservice asks for the accounts at start-up: it gets each one once, with whether its payouts are
    /// connected (Kappali pendings/340).
    /// </summary>
    [Fact]
    public async Task GetSnapshotPageAsync_SeveralPages_BringsEveryAccountOnceWithItsPayouts()
    {
        // Arrange
        var paying = Connected(Guid.NewGuid());
        paying.ConnectPayouts(new PayoutsConnection(StoredCredentials.Create(null, new Dictionary<string, string> { ["payoutsApiKey"] = "vault:v1:api" }, new Dictionary<string, string> { ["payoutsApiKey"] = "4444" }), new PayoutsSourceAccount("WOMPI_ACCOUNT", "WOMPI", null, null)), Guid.NewGuid());
        var rejected = Connected(Guid.NewGuid());
        rejected.ConnectPayouts(new PayoutsConnection(paying.PayoutsCredentials!, paying.PayoutsSourceAccount!), Guid.NewGuid());
        rejected.RegisterRejection("120", 1);
        var pending = MerchantAccountAggregate.CreatePending(Guid.NewGuid(), "CO", Guid.NewGuid());
        MerchantAccountAggregate[] accounts = [paying, Connected(Guid.NewGuid()), rejected, pending];

        foreach (var account in accounts)
        {
            await repository.UpdateWithRetryAsync(() => Task.FromResult(account), _ => true, CancellationToken.None);
        }

        // Act
        var first = await repository.GetSnapshotPageAsync(null, 1, 3, CancellationToken.None);
        var second = await repository.GetSnapshotPageAsync(null, 2, 3, CancellationToken.None);
        var single = await repository.GetSnapshotPageAsync(paying.Tenant, 1, 3, CancellationToken.None);

        // Assert
        var snapshots = first.Concat(second).Select(account => account.TakeSnapshot()).ToDictionary(snapshot => snapshot.Tenant);
        Assert.Equal((3, 1, 4), (first.Count, second.Count, snapshots.Count));
        Assert.Equal((true, false, true, false), (snapshots[accounts[0].Tenant].PayoutsConnected, snapshots[accounts[1].Tenant].PayoutsConnected, snapshots[rejected.Tenant].PayoutsConnected, snapshots[pending.Tenant].PayoutsConnected));
        Assert.Equal((MerchantAccountStatus.Active, MerchantAccountStatus.Invalid, "Wompi", null), (snapshots[paying.Tenant].Status, snapshots[rejected.Tenant].Status, snapshots[paying.Tenant].Provider, snapshots[pending.Tenant].Provider));
        Assert.Equal(paying.Id, Assert.Single(single).Id);
    }

    [Fact]
    public async Task GetByTenantAsync_ConnectedAccount_ReadsBackItsConnection()
    {
        // Arrange
        var tenant = Guid.NewGuid();
        var account = Connected(tenant);
        account.ConnectPayouts(new PayoutsConnection(StoredCredentials.Create(null, new Dictionary<string, string> { ["payoutsApiKey"] = "vault:v1:api" }, new Dictionary<string, string> { ["payoutsApiKey"] = "4444" }), new PayoutsSourceAccount("WOMPI_ACCOUNT", "WOMPI", null, null)), Guid.NewGuid());

        await repository.UpdateWithRetryAsync(() => Task.FromResult(account), _ => true, CancellationToken.None);

        // Act
        var stored = await repository.GetByTenantAsync(tenant, CancellationToken.None);

        // Assert
        Assert.Equal((MerchantAccountStatus.Active, (MerchantAccountEnvironment?)MerchantAccountEnvironment.Sandbox, "Wompi", "1111", "pub_test_tenant", true, "vault:v1:api", "WOMPI_ACCOUNT"), (stored!.Status, stored.Environment, stored.Provider, stored.CollectCredentials!.Hints["privateKey"], stored.CollectCredentials.Values["publicKey"], stored.PayoutsEnabled, stored.PayoutsCredentials!.Sealed["payoutsApiKey"], stored.PayoutsSourceAccount!.Id));
    }

    [Fact]
    public async Task AnyConnectedToAsync_AccountConnectedToTheGatewayInTheCountry_IsTrue()
    {
        // Arrange
        var account = Connected(Guid.NewGuid());

        await repository.UpdateWithRetryAsync(() => Task.FromResult(account), _ => true, CancellationToken.None);

        // Act
        var inUse = (await repository.AnyConnectedToAsync("Wompi", "CO", CancellationToken.None), await repository.AnyConnectedToAsync("Wompi", "MX", CancellationToken.None));

        // Assert
        Assert.Equal((true, false), inUse);
    }

    private static MerchantAccountAggregate Connected(Guid tenant)
    {
        var account = MerchantAccountAggregate.CreatePending(tenant, "CO", Guid.NewGuid());
        var credentials = StoredCredentials.Create(new Dictionary<string, string> { ["publicKey"] = "pub_test_tenant" }, new Dictionary<string, string> { ["privateKey"] = "vault:v1:prv" }, new Dictionary<string, string> { ["privateKey"] = "1111" });

        account.Connect(new MerchantConnection("Wompi", MerchantAccountEnvironment.Sandbox, "Comercio SAS", credentials), Guid.NewGuid());

        return account;
    }
}
