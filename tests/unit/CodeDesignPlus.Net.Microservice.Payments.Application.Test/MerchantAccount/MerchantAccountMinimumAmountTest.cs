using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// The collection account tells the front desk the smallest amount its gateway accepts online, from the catalog of its
/// country, so the screen offers the QR code only when it can be paid (pendings/665, pendings/792).
/// </summary>
public class MerchantAccountMinimumAmountTest
{
    private static readonly PaymentProvidersOptions Options = new()
    {
        DefaultReturnUrl = new Uri("https://www.example.com/return"),
        EventsBaseUrl = new Uri("https://www.example.com/notify/")
    };

    [Fact]
    public async Task View_WompiAccountInColombia_CarriesTheMinimumOfTheCatalog()
    {
        // Act
        var dto = await Views().ViewAsync(TestData.ActiveAccount(), CancellationToken.None);

        // Assert
        Assert.Equal((150_000L, "COP"), (Assert.Single(dto.MinimumAmounts).Amount, dto.MinimumAmounts[0].Currency));
    }

    [Fact]
    public void Pending_AccountWithoutGateway_CarriesNoMinimum()
    {
        // Act
        var dto = MerchantAccountDto.Pending(TestData.Tenant, "CO");

        // Assert
        Assert.Empty(dto.MinimumAmounts);
    }

    [Fact]
    public async Task View_GatewayNotInTheCatalogOfItsCountry_CarriesNone()
    {
        // Act
        var dto = await new MerchantAccountViews(TestData.NoTerms(), TestData.NoGateways(), Microsoft.Extensions.Options.Options.Create(Options)).ViewAsync(TestData.ActiveAccount(), CancellationToken.None);

        // Assert
        Assert.Empty(dto.MinimumAmounts);
    }

    private static MerchantAccountViews Views() => new(TestData.Terms(), TestData.NoGateways(), Microsoft.Extensions.Options.Options.Create(Options));
}
