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
    public async Task SeedAsync_EntryAlreadyStored_IsNotCreatedAgain()
    {
        // Arrange
        var stored = Stored(payoutTransactionTax: 40);
        repository.Setup(x => x.FindAsync<PaymentGatewayCountryAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        // Act
        var inserted = await Service().SeedAsync(repository.Object, PaymentGatewayCountrySeedService.Load("co"), CancellationToken.None);

        // Assert
        Assert.Equal(0, inserted);
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.Verify(x => x.UpdateAsync(It.IsAny<PaymentGatewayCountryAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SeedAsync_EntryStoredBeforeTheTransactionTax_CompletesItByKey()
    {
        // Arrange: rule 25, what the seed gained reaches the entry already stored.
        var stored = Stored(payoutTransactionTax: null);
        repository.Setup(x => x.FindAsync<PaymentGatewayCountryAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        // Act
        await Service().SeedAsync(repository.Object, PaymentGatewayCountrySeedService.Load("co"), CancellationToken.None);

        // Assert
        Assert.Equal(40, stored.PayoutTransactionTaxBasisPoints);
        repository.Verify(x => x.UpdateAsync(stored, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static PaymentGatewayCountryAggregate Stored(int? payoutTransactionTax)
    {
        var seed = PaymentGatewayCountrySeedService.Load("co").Single();

        return PaymentGatewayCountryAggregate.Create(PaymentGatewayCountryAggregate.IdFor(seed.Gateway, seed.Country, seed.Currency), seed.Gateway, seed.Country, seed.Currency, seed.ToTerms() with { PayoutTransactionTaxBasisPoints = payoutTransactionTax }, Guid.NewGuid());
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
