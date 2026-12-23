using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetPayoutBanks;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Cache.Abstractions;
using CodeDesignPlus.Net.ValueObjects.Location;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Banks;

/// <summary>
/// The bank of a beneficiary is chosen from the catalog of the country, with or without a gateway, and the gateway's list
/// only says which of them it pays to, matched by the ACH code (pendings/809).
/// </summary>
public class PayoutBanksTest
{
    private readonly Mock<IBankRepository> banks = new();
    private readonly Mock<IPayoutConnections> connections = new();
    private readonly Mock<IPayoutProvider> gateway = new();
    private readonly Mock<ICacheManager> cache = new();
    private readonly Mock<IUserContext> user = new();
    private readonly PayoutConnection connection;

    public PayoutBanksTest()
    {
        gateway.SetupGet(x => x.Code).Returns("Wompi");
        gateway.Setup(x => x.GetBanksAsync(It.IsAny<MerchantCredentials>(), It.IsAny<CancellationToken>())).ReturnsAsync([new PayoutBank("fe0dc841-bancolombia", "Bancolombia", "1007"), new PayoutBank("6e422ee9-nequi", "Nequi", "1507")]);
        connection = new PayoutConnection(TestData.ActiveAccount("WOMPI_ACCOUNT"), TestData.Credentials() with { PayoutsSourceAccountId = "WOMPI_ACCOUNT" }, gateway.Object);
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(connection);
        user.SetupGet(x => x.Tenant).Returns(TestData.Tenant);
        banks.Setup(x => x.GetActiveByCountryAsync("CO", It.IsAny<CancellationToken>())).ReturnsAsync([Bank("1507", "Nequi", true), Bank("1047", "Banco Mundo Mujer"), Bank("1007", "Bancolombia")]);
    }

    [Fact]
    public async Task GetPayoutBanks_WithAGateway_ListsTheCatalogByNameSayingWhichItPays()
    {
        // Act
        var result = await Handler().Handle(new GetPayoutBanksQuery(), CancellationToken.None);

        // Assert
        Assert.Equal("Wompi", result.Provider);
        Assert.Equal(["1047:False", "1007:True", "1507:True"], result.Banks.Select(x => $"{x.Id}:{x.PaidByGateway}"));
    }

    [Fact]
    public async Task GetPayoutBanks_WithoutAGateway_StillListsTheWholeCatalog()
    {
        // Arrange: the account can be registered before any gateway is connected.
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection?)null);

        // Act
        var result = await Handler().Handle(new GetPayoutBanksQuery(), CancellationToken.None);

        // Assert
        Assert.Equal(((string?)null, 3, 0), (result.Provider, result.Banks.Count, result.Banks.Count(x => x.PaidByGateway)));
    }

    [Fact]
    public async Task Payability_BeneficiaryAtABankTheGatewayPays_IsPayableAndNamesTheGateway()
    {
        // Arrange
        var views = new[] { View("1007"), View("1047"), View("1507", isActive: false) };

        // Act
        await new BeneficiaryPayability(connections.Object, GatewayBanks()).ApplyAsync(TestData.Tenant, views, CancellationToken.None);

        // Assert
        Assert.Equal(["1007:True:Wompi", "1047:False:", "1507:False:"], views.Select(x => $"{x.BankCode}:{x.PayableByGateway}:{x.Provider}"));
    }

    [Fact]
    public async Task Payability_WithoutAGateway_NothingIsPayable()
    {
        // Arrange
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection?)null);
        var views = new[] { View("1007") };

        // Act
        await new BeneficiaryPayability(connections.Object, GatewayBanks()).ApplyAsync(TestData.Tenant, views, CancellationToken.None);

        // Assert
        Assert.Equal((false, (string?)null), (views[0].PayableByGateway, views[0].Provider));
    }

    [Fact]
    public async Task GatewayBanks_ListAlreadyInTheCache_DoesNotCallTheGateway()
    {
        // Arrange
        cache.Setup(x => x.ExistsAsync("PayoutBanks:Wompi:Sandbox")).ReturnsAsync(true);
        cache.Setup(x => x.GetAsync<List<PayoutBank>>("PayoutBanks:Wompi:Sandbox")).ReturnsAsync([new PayoutBank("b38b9c92-davivienda", "Banco Davivienda SA", "1051")]);

        // Act
        var bank = await GatewayBanks().FindAsync(connection, "1051", CancellationToken.None);

        // Assert
        Assert.Equal("b38b9c92-davivienda", bank?.Id);
        gateway.Verify(x => x.GetBanksAsync(It.IsAny<MerchantCredentials>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GatewayBanks_ListNotInTheCache_ReadsItAndKeepsItForTheConfiguredTime()
    {
        // Act
        var bank = await GatewayBanks().FindAsync(connection, "1007", CancellationToken.None);

        // Assert
        Assert.Equal("fe0dc841-bancolombia", bank?.Id);
        cache.Verify(x => x.SetAsync("PayoutBanks:Wompi:Sandbox", It.Is<List<PayoutBank>>(l => l.Count == 2), TimeSpan.FromHours(3)), Times.Once);
    }

    [Fact]
    public void GatewayBanks_CachedList_ReadsBackWithItsClearingCode()
    {
        // Arrange: the cache keeps the list as JSON.
        var json = JsonSerializer.Serialize(new List<PayoutBank> { new("b38b9c92-davivienda", "Banco Davivienda SA", "1051") });

        // Act
        var bank = Assert.Single(JsonSerializer.Deserialize<List<PayoutBank>>(json));

        // Assert
        Assert.Equal(("b38b9c92-davivienda", "1051"), (bank.Id, bank.ClearingCode));
    }

    private static BanksAggregate Bank(string code, string name, bool isElectronicDeposit = false) => BanksAggregate.Create(BanksAggregate.IdFor("CO", code), "CO", code, name, null, isElectronicDeposit, TestData.User);

    private static BeneficiaryDto View(string bankCode, bool isActive = true) => new() { Id = Guid.NewGuid(), BankCode = bankCode, IsActive = isActive, Provider = "stale" };

    private GatewayBanks GatewayBanks() => new(cache.Object, Microsoft.Extensions.Options.Options.Create(new PaymentProvidersOptions { DefaultReturnUrl = new Uri("https://www.example.com"), EventsBaseUrl = new Uri("https://www.example.com"), SecretsKeyName = "key", PayoutBanksCacheLifetime = TimeSpan.FromHours(3) }));

    private GetPayoutBanksQueryHandler Handler() => new(banks.Object, connections.Object, GatewayBanks(), user.Object, TenantIn("CO").Object);

    private static Mock<Security.Abstractions.ITenant> TenantIn(string alpha2)
    {
        var tenant = new Mock<Security.Abstractions.ITenant>();
        tenant.SetupGet(x => x.IsLoaded).Returns(true);
        tenant.SetupGet(x => x.Country).Returns(Country.Create(Guid.NewGuid(), alpha2, alpha2, alpha2 + "X", 170, "+57", "America/Bogota", CodeDesignPlus.Net.ValueObjects.Financial.Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", 2, 170)));

        return tenant;
    }
}
