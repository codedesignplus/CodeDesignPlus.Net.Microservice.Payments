using System.Linq;
using System.Reflection;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.CreatePendingMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.DisconnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Location;
using Microsoft.Extensions.Options;
using Xunit;
using DomainErrors = CodeDesignPlus.Net.Microservice.Payments.Domain.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// The collection account is born with the tenant and without gateway, is connected only once to a gateway of its country,
/// and never answers a secret.
/// </summary>
public class MerchantAccountCommandsTest
{
    private static readonly Uri EventsBaseUrl = new("https://www.example.com/notify/");

    private readonly Mock<IMerchantAccountRepository> repository = new();
    private readonly Mock<IMerchantAccountConnector> connector = new();
    private readonly Mock<IUserContext> user = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly Mock<IMerchantSecretsCache> cache = new();
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private MerchantAccountAggregate? stored;

    public MerchantAccountCommandsTest()
    {
        user.SetupGet(x => x.Tenant).Returns(TestData.Tenant);
        user.SetupGet(x => x.IdUser).Returns(TestData.User);

        repository.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(() => stored);
        repository
            .Setup(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<MerchantAccountAggregate>>>(), It.IsAny<Func<MerchantAccountAggregate, bool>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<Task<MerchantAccountAggregate>>, Func<MerchantAccountAggregate, bool>, CancellationToken>(async (load, mutate, _) =>
            {
                var entity = await load();

                if (entity is null || !mutate(entity))
                {
                    return false;
                }

                stored = entity;

                return true;
            });

        connector
            .Setup(x => x.ValidateCollectAsync(It.IsAny<MerchantAccountAggregate>(), "Wompi", It.IsAny<IReadOnlyDictionary<string, string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MerchantConnection("Wompi", MerchantAccountEnvironment.Sandbox, "Comercio SAS", TestData.StoredCollect()));

        providers.Setup(x => x.CapabilitiesOf(It.Is<string?>(code => code == "Wompi"))).Returns([PaymentGatewayCapability.Collect, PaymentGatewayCapability.Payouts]);
        providers.Setup(x => x.CapabilitiesOf(It.Is<string?>(code => code != "Wompi"))).Returns([]);
    }

    [Fact]
    public async Task CreatePending_NewTenant_IsBornWithoutGateway()
    {
        // Act
        await new CreatePendingMerchantAccountCommandHandler(repository.Object, pubsub.Object)
            .Handle(new CreatePendingMerchantAccountCommand(TestData.Tenant, "CO", TestData.User), CancellationToken.None);

        // Assert
        Assert.Equal((MerchantAccountAggregate.IdFor(TestData.Tenant), MerchantAccountStatus.PendingConnection, (string?)null, "CO"), (stored!.Id, stored.Status, stored.Provider, stored.Country));
        pubsub.Verify(x => x.PublishAsync(It.Is<IReadOnlyList<IDomainEvent>>(events => events.OfType<MerchantAccountCreatedDomainEvent>().Any()), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Connect_AccountAlreadyConnected_ThrowsBeforeTouchingTheKeys()
    {
        // Arrange
        stored = TestData.ActiveAccount();

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await ConnectHandler().Handle(ConnectCommand(), CancellationToken.None));

        // Assert
        Assert.Equal(DomainErrors.MerchantAccountIsAlreadyConnected.GetCode(), exception.Code);
        connector.Verify(x => x.ValidateCollectAsync(It.IsAny<MerchantAccountAggregate>(), It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, string>?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Connect_TenantCreatedBeforeAccountsExisted_CreatesAndConnectsIt()
    {
        // Arrange
        stored = null;

        // Act
        var dto = await ConnectHandler().Handle(ConnectCommand(), CancellationToken.None);

        // Assert
        Assert.Equal((MerchantAccountStatus.Active, "Wompi", "nant", "https://www.example.com/notify/wompi", "https://www.example.com/notify/wompi/payouts"), (dto.Status, dto.Provider, dto.Credentials.Single(x => x.Key == "privateKey").Hint, dto.EventsUrl, dto.PayoutsEventsUrl));
    }

    [Fact]
    public async Task Connect_ConnectedAccount_AnswersTheRatesAndMinimumsOfTheCatalog()
    {
        // Arrange
        stored = TestData.PendingAccount();

        // Act
        var dto = await ConnectHandler().Handle(ConnectCommand(), CancellationToken.None);

        // Assert
        Assert.Equal((265, true, 150_000L, 184_900L), (dto.FeeSchedule!.Default.RateBasisPoints, dto.FeeScheduleIsDefault, dto.ProviderMinimumAmounts.Single().Amount, dto.PayoutFees.Single().FixedAmount));
    }

    [Fact]
    public async Task Disconnect_ConnectedAccount_ForgetsTheCiphertextAndTheHints()
    {
        // Arrange
        stored = TestData.ActiveAccount();

        // Act
        await new DisconnectMerchantAccountCommandHandler(repository.Object, cache.Object, user.Object, pubsub.Object).Handle(new DisconnectMerchantAccountCommand(), CancellationToken.None);

        // Assert
        cache.Verify(x => x.Forget(stored!.Id), Times.Once);
        Assert.Equal((MerchantAccountStatus.Disabled, (StoredCredentials?)null, (string?)null), (stored!.Status, stored.CollectCredentials, stored.Provider));
    }

    [Fact]
    public async Task GetMerchantAccount_TenantWithoutAccount_IsPendingConnection()
    {
        // Arrange
        stored = null;

        // Act
        var dto = await QueryHandler(TenantIn("CO")).Handle(new GetMerchantAccountQuery(TestData.Tenant), CancellationToken.None);

        // Assert
        Assert.Equal((MerchantAccountStatus.PendingConnection, false), (dto.Status, dto.PayoutsEnabled));
    }

    [Fact]
    public async Task GetMerchantAccount_TenantWithoutAccount_AnswersItsCountryWithoutGateway()
    {
        // Arrange: a tenant created before collection accounts existed.
        stored = null;

        // Act
        var dto = await QueryHandler(TenantIn("CO")).Handle(new GetMerchantAccountQuery(TestData.Tenant), CancellationToken.None);

        // Assert
        Assert.Equal(("CO", (string?)null), (dto.Country, dto.Provider));
    }

    [Fact]
    public async Task GetMerchantAccount_CallWithoutTheTenantInContext_LoadsItsCountry()
    {
        // Arrange: a worker over gRPC sends the tenant only in the request.
        stored = null;
        var tenant = TenantIn("CO");
        tenant.SetupGet(x => x.IsLoaded).Returns(false);
        tenant.Setup(x => x.SetAsync(TestData.Tenant, It.IsAny<CancellationToken>())).Callback(() => tenant.SetupGet(x => x.IsLoaded).Returns(true)).Returns(Task.CompletedTask);

        // Act
        var dto = await QueryHandler(tenant).Handle(new GetMerchantAccountQuery(TestData.Tenant), CancellationToken.None);

        // Assert
        Assert.Equal("CO", dto.Country);
        tenant.Verify(x => x.SetAsync(TestData.Tenant, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MerchantAccountDto_LiveAccount_ShowsProduction()
    {
        // Act
        var dto = await Views().ViewAsync(TestData.ActiveAccount(environment: MerchantAccountEnvironment.Production), CancellationToken.None);

        // Assert
        Assert.Equal(MerchantAccountEnvironment.Production, dto.Environment);
    }

    [Fact]
    public async Task MerchantAccountDto_ConnectedPayouts_ShowsTheSourceAccountAndOnlyHints()
    {
        // Act
        var dto = await Views().ViewAsync(TestData.ActiveAccount(payoutsSourceAccountId: "WOMPI_ACCOUNT"), CancellationToken.None);

        // Assert
        Assert.Equal(("WOMPI_ACCOUNT", "4321", (string?)null, true), (dto.PayoutsSourceAccount!.Id, dto.Credentials.Single(x => x.Key == "payoutsApiKey").Hint, dto.Credentials.Single(x => x.Key == "payoutsApiKey").Value, dto.PayoutsEnabled));
    }

    [Fact]
    public async Task MerchantAccountDto_GatewayWallet_ShowsItsKindWithoutBankNorNumber()
    {
        // Act
        var dto = await Views().ViewAsync(TestData.ActiveAccount(payoutsSourceAccountId: "WOMPI_ACCOUNT"), CancellationToken.None);

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.GatewayWallet, (string?)null, (string?)null, (string?)null), (dto.PayoutsSourceAccount!.Kind, dto.PayoutsSourceAccount.AccountType, dto.PayoutsSourceAccount.BankName, dto.PayoutsSourceAccount.MaskedNumber));
    }

    [Fact]
    public void PayoutsSourceAccountDto_StoredWithTheWholeNumber_ShowsOnlyItsLastFour()
    {
        // Arrange: a source account stored before the number was masked.
        var stored = new PayoutsSourceAccount("bank-1", "AHORROS", "Bancolombia", "9999999999");

        // Act
        var dto = PayoutsSourceAccountDto.From(stored);

        // Assert
        Assert.Equal("•••• 9999", dto!.MaskedNumber);
    }

    [Fact]
    public async Task MerchantAccountDto_AccountWithoutKeys_ShowsNoEnvironmentNorUrls()
    {
        // Act
        var dto = await Views().ViewAsync(TestData.PendingAccount(), CancellationToken.None);

        // Assert
        Assert.Equal(((MerchantAccountEnvironment?)null, (string?)null, (string?)null), (dto.Environment, dto.EventsUrl, dto.PayoutsEventsUrl));
    }

    [Fact]
    public void MerchantAccountDto_Properties_NameNoSecret()
    {
        // Arrange: only hints may leave; a property named after a secret without "Hint" would be the secret itself.
        var properties = typeof(MerchantAccountDto).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(x => x.Name);

        // Act
        var leaking = properties.Where(name => (name.Contains("Private", StringComparison.Ordinal) || name.Contains("Secret", StringComparison.Ordinal) || name.Contains("ApiKey", StringComparison.Ordinal)) && !name.EndsWith("Hint", StringComparison.Ordinal)).ToList();

        // Assert
        Assert.Empty(leaking);
    }

    private MerchantAccountViews Views() => new(TestData.Terms(), providers.Object, Options());

    private ConnectMerchantAccountCommandHandler ConnectHandler() => new(repository.Object, connector.Object, Views(), user.Object, TenantIn("CO").Object, pubsub.Object, cache.Object);

    private GetMerchantAccountQueryHandler QueryHandler(Mock<Security.Abstractions.ITenant> tenant) => new(repository.Object, user.Object, tenant.Object, Views());

    private static Mock<Security.Abstractions.ITenant> TenantIn(string alpha2)
    {
        var tenant = new Mock<Security.Abstractions.ITenant>();
        tenant.SetupGet(x => x.IsLoaded).Returns(true);
        tenant.SetupGet(x => x.Country).Returns(Country.Create(Guid.NewGuid(), alpha2, alpha2, alpha2 + "X", 170, "+57", "America/Bogota", CodeDesignPlus.Net.ValueObjects.Financial.Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", 2, 170)));

        return tenant;
    }

    private static ConnectMerchantAccountCommand ConnectCommand() => new("Wompi", TestGateway.CollectInput());

    private static IOptions<PaymentProvidersOptions> Options() => Microsoft.Extensions.Options.Options.Create(new PaymentProvidersOptions
    {
        DefaultReturnUrl = new Uri("https://www.example.com/return"),
        EventsBaseUrl = EventsBaseUrl
    });
}
