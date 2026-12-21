using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Seeds;
using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Seeds;

/// <summary>
/// The catalog of gateways of Colombia is seeded as data (pendings/792): Wompi in pesos, created once and never
/// overwritten, so what the Super Admin changes or removes stays as it left it.
/// </summary>
public class PaymentGatewayCountrySeedServiceTest
{
    private readonly Mock<IPaymentGatewayCountryRepository> repository = new();

    [Fact]
    public void Load_Colombia_IsWompiInPesosWithItsPublishedTerms()
    {
        // Act
        var entry = Assert.Single(PaymentGatewayCountrySeedService.Load("co"));

        // Assert
        Assert.Equal(("Wompi", "CO", "COP", 265, 70_000L, 150_000L), (entry.Gateway, entry.Country, entry.Currency, entry.CollectFee.RateBasisPoints, entry.CollectFee.FixedAmountMinor, entry.MinimumCollectAmountMinor));
    }

    [Fact]
    public void Load_Colombia_BuildsValidTerms()
    {
        // Act
        var terms = PaymentGatewayCountrySeedService.Load("co").Single().ToTerms();

        // Assert
        Assert.Equal(("COP", "BANCOLOMBIA_QR"), (terms.PayoutFee!.FixedAmount.Currency, terms.CollectFees.ByPaymentMethod!.Single().PaymentMethodType));
    }

    [Fact]
    public void Load_CountryWithoutFile_Throws()
    {
        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => PaymentGatewayCountrySeedService.Load("zz"));

        // Assert
        Assert.Contains("zz", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeedAsync_EntryAlreadyStored_IsNotTouched()
    {
        // Arrange
        repository.Setup(x => x.ExistsAsync<PaymentGatewayCountryAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var inserted = await Service().SeedAsync(repository.Object, PaymentGatewayCountrySeedService.Load("co"), CancellationToken.None);

        // Assert
        Assert.Equal(0, inserted);
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SeedAsync_EmptyCatalog_CreatesTheEntryWithItsDeterministicId()
    {
        // Arrange
        PaymentGatewayCountryAggregate? created = null;
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>())).Callback<PaymentGatewayCountryAggregate, CancellationToken>((entry, _) => created = entry).ReturnsAsync(true);

        // Act
        await Service().SeedAsync(repository.Object, PaymentGatewayCountrySeedService.Load("co"), CancellationToken.None);

        // Assert
        Assert.Equal(PaymentGatewayCountryAggregate.IdFor("Wompi", "CO", "COP"), created!.Id);
    }

    private static PaymentGatewayCountrySeedService Service() => new(Mock.Of<IServiceScopeFactory>(), new ConfigurationBuilder().Build(), Mock.Of<ILogger<PaymentGatewayCountrySeedService>>());
}
