using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Fees;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;

/// <summary>
/// The commission comes from the tenant's rates, from the ones its gateway publishes in the catalog of its country when it
/// set none, and from the gateway when it reports it.
/// </summary>
public class ProviderFeeCalculatorTest
{
    private static readonly Money Gross = Money.FromLong(1_000_000L, "COP");

    private readonly Mock<IMerchantAccountRepository> accounts = new();

    [Fact]
    public async Task ForAsync_AccountWithoutRates_UsesTheOnesOfTheCatalog()
    {
        // Arrange
        accounts.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.ActiveAccount());

        // Act
        var fee = await Calculator().ForAsync(TestData.Payment(), Gross, "PSE", null, CancellationToken.None);

        // Assert
        Assert.Equal((96_500L, 18_335L, ProviderFeeSources.Calculated), (fee!.Fee.Amount, fee.Tax.Amount, fee.Source));
    }

    [Fact]
    public async Task ForAsync_AccountWithItsOwnRates_UsesThem()
    {
        // Arrange
        var account = TestData.ActiveAccount();

        account.SetFeeSchedule(ProviderFeeSchedule.Create(ProviderFeeRate.Create(199, Money.FromLong(50_000L, "COP"), 1900), null), TestData.User);
        accounts.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(account);

        // Act
        var fee = await Calculator().ForAsync(TestData.Payment(), Gross, "PSE", null, CancellationToken.None);

        // Assert
        Assert.Equal((69_900L, 13_281L), (fee!.Fee.Amount, fee.Tax.Amount));
    }

    [Fact]
    public async Task ForAsync_PlatformAccount_UsesTheCatalogWithoutLookingForATenantAccount()
    {
        // Act
        var fee = await Calculator().ForAsync(TestData.Payment(platformAccount: true), Gross, "CARD", null, CancellationToken.None);

        // Assert
        Assert.Equal(96_500L, fee!.Fee.Amount);
        accounts.Verify(x => x.GetByTenantAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ForAsync_ProviderReportsIt_TheReportedOnePrevails()
    {
        // Arrange
        var reported = new ProviderFee(Money.FromLong(96_000L, "COP"), Money.FromLong(18_240L, "COP"), ProviderFeeSources.Calculated);

        // Act
        var fee = await Calculator().ForAsync(TestData.Payment(platformAccount: true), Gross, "PSE", reported, CancellationToken.None);

        // Assert
        Assert.Equal((96_000L, 18_240L, ProviderFeeSources.Reported), (fee!.Fee.Amount, fee.Tax.Amount, fee.Source));
    }

    [Fact]
    public async Task ForAsync_GatewayNotInTheCatalog_IsUnknown()
    {
        // Act
        var fee = await Calculator(withDefault: false).ForAsync(TestData.Payment(platformAccount: true), Gross, "PSE", null, CancellationToken.None);

        // Assert
        Assert.Null(fee);
    }

    [Fact]
    public async Task ForAsync_PaymentMethodWithItsOwnRateInTheCatalog_UsesIt()
    {
        // Arrange
        accounts.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.ActiveAccount());

        // Act
        var fee = await Calculator().ForAsync(TestData.Payment(), Gross, "BANCOLOMBIA_QR", null, CancellationToken.None);

        // Assert
        Assert.Equal((10_000L, 1_900L), (fee!.Fee.Amount, fee.Tax.Amount));
    }

    private ProviderFeeCalculator Calculator(bool withDefault = true)
    {
        var terms = withDefault ? TestData.Terms() : TestData.NoTerms();

        return new ProviderFeeCalculator(accounts.Object, terms, Mock.Of<ILogger<ProviderFeeCalculator>>());
    }
}
