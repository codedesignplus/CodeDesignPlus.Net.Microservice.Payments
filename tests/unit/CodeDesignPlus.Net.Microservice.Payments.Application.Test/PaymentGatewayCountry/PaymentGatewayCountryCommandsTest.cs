using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountFeeSchedule;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.CreatePaymentGatewayCountry;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.DeletePaymentGatewayCountry;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.PaymentGatewayCountry;

/// <summary>
/// The Super Admin keeps the catalog of gateways by country (pendings/792): one entry per gateway, country and currency,
/// with payouts terms only for a gateway that pays third parties, and none removed while an account is connected to it.
/// </summary>
public class PaymentGatewayCountryCommandsTest
{
    private readonly Mock<IPaymentGatewayCountryRepository> repository = TestData.Catalog();
    private readonly Mock<IMerchantAccountRepository> accounts = new();
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private readonly Mock<ICurrencyGrpc> currencies = new();
    private readonly Mock<IUserContext> user = new();
    private readonly Mock<IPubSub> pubsub = new();

    public PaymentGatewayCountryCommandsTest()
    {
        user.SetupGet(x => x.IdUser).Returns(TestData.User);
        providers.Setup(x => x.FindGateway("Wompi")).Returns(TestGateway.Mock().Object);
        providers.Setup(x => x.CapabilitiesOf("Wompi")).Returns([PaymentGatewayCapability.Collect]);
        currencies.Setup(x => x.GetCurrencyAsync(It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((Guid? _, string code, int? _, string _, CancellationToken _) => Currency.Create(Guid.NewGuid(), code, code, "$", 2, 170));
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    [Fact]
    public async Task Create_SecondEntryOfTheSameGatewayCountryAndCurrency_IsRefused()
    {
        // Act
        var error = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await CreateHandler().Handle(Create("CO", "COP", payouts: false), CancellationToken.None));

        // Assert
        Assert.Equal(Errors.PaymentGatewayCountryAlreadyExists.GetCode(), error.Code);
    }

    [Fact]
    public async Task Create_PayoutTermsForAGatewayThatDoesNotPayThirdParties_IsRefused()
    {
        // Act
        var error = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await CreateHandler().Handle(Create("MX", "MXN", payouts: true), CancellationToken.None));

        // Assert
        Assert.Equal(Errors.PaymentGatewayCannotPayThirdPartiesInCatalog.GetCode(), error.Code);
    }

    [Fact]
    public async Task Create_NewCountry_StoresItInMinorUnits()
    {
        // Arrange
        PaymentGatewayCountryAggregate? created = null;
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>())).Callback<PaymentGatewayCountryAggregate, CancellationToken>((entry, _) => created = entry).ReturnsAsync(true);

        // Act
        await CreateHandler().Handle(Create("mx", "mxn", payouts: false), CancellationToken.None);

        // Assert
        Assert.Equal(("MX", "MXN", 265, 150_000L), (created!.Country, created.Currency, created.CollectFees.Default.RateBasisPoints, created.MinimumCollectAmount.Amount));
    }

    [Fact]
    public async Task Delete_EntryWithAConnectedAccount_IsRefused()
    {
        // Arrange
        var entry = TestData.WompiColombia();
        repository.Setup(x => x.FindAsync<PaymentGatewayCountryAggregate>(entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
        accounts.Setup(x => x.AnyConnectedToAsync("Wompi", "CO", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var error = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await DeleteHandler().Handle(new DeletePaymentGatewayCountryCommand(entry.Id), CancellationToken.None));

        // Assert
        Assert.Equal((Errors.PaymentGatewayCountryIsInUse.GetCode(), false), (error.Code, entry.IsDeleted));
    }

    [Fact]
    public async Task Delete_EntryWithoutAccounts_IsRemoved()
    {
        // Arrange
        var entry = TestData.WompiColombia();
        repository.Setup(x => x.FindAsync<PaymentGatewayCountryAggregate>(entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(entry);

        // Act
        await DeleteHandler().Handle(new DeletePaymentGatewayCountryCommand(entry.Id), CancellationToken.None);

        // Assert
        Assert.True(entry.IsDeleted);
    }

    private CreatePaymentGatewayCountryCommandHandler CreateHandler() => new(repository.Object, providers.Object, currencies.Object, user.Object, pubsub.Object);

    private DeletePaymentGatewayCountryCommandHandler DeleteHandler() => new(repository.Object, accounts.Object, user.Object, pubsub.Object);

    private static CreatePaymentGatewayCountryCommand Create(string country, string currency, bool payouts) => new(Guid.NewGuid(), "Wompi", country, currency, new PaymentGatewayCountryTermsInput(
        true,
        new ProviderFeeRateInput(2.65m, new MoneyInput(700m, currency), 19m),
        null,
        payouts ? new ProviderFeeRateInput(0.4m, new MoneyInput(1_849m, currency), 19m) : null,
        new MoneyInput(1_500m, currency),
        null,
        null));
}
