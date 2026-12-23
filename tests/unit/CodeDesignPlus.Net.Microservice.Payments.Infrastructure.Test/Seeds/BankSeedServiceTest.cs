using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Seeds;
using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Seeds;

/// <summary>
/// The catalog of banks of Colombia is seeded from Wompi's list, keyed by the ACH code, and reconciled by that key without
/// overwriting what the Super Admin changed (pendings/809).
/// </summary>
public class BankSeedServiceTest
{
    private readonly Mock<IBankRepository> repository = new();

    [Fact]
    public void Load_Colombia_KeysEachBankByItsAchCodeOnce()
    {
        // Act
        var banks = BankSeedService.Load("co");

        // Assert
        Assert.Equal((55, 55), (banks.Count, banks.Select(x => x.Code).Distinct().Count()));
    }

    [Theory]
    [InlineData("1007", "Bancolombia", false)]
    [InlineData("1051", "Banco Davivienda", false)]
    [InlineData("1507", "Nequi", true)]
    [InlineData("1551", "Daviplata", true)]
    public void Load_Colombia_HasTheBanksOfTheBeneficiariesAndTheWallets(string code, string name, bool isElectronicDeposit)
    {
        // Act
        var bank = BankSeedService.Load("co").Single(x => x.Code == code);

        // Assert
        Assert.Equal(("CO", name, isElectronicDeposit), (bank.Country, bank.Name, bank.IsElectronicDeposit));
    }

    [Fact]
    public void Load_CountryWithoutFile_Throws()
    {
        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => BankSeedService.Load("zz"));

        // Assert
        Assert.Contains("zz", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeedAsync_EmptyCatalog_CreatesEveryBankWithItsDeterministicId()
    {
        // Arrange
        var created = new List<BanksAggregate>();
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<BanksAggregate>(), It.IsAny<CancellationToken>())).Callback<BanksAggregate, CancellationToken>((bank, _) => created.Add(bank)).ReturnsAsync(true);

        // Act
        var inserted = await Service().SeedAsync(repository.Object, BankSeedService.Load("co"), CancellationToken.None);

        // Assert
        Assert.Equal((55, BanksAggregate.IdFor("CO", "1051")), (inserted, created.Single(x => x.Code == "1051").Id));
    }

    [Fact]
    public async Task SeedAsync_BankRenamedByTheSuperAdmin_KeepsItsNameAndGetsTheMissingLegalId()
    {
        // Arrange: rule 25, reconciled by country and code.
        var stored = BanksAggregate.Create(BanksAggregate.IdFor("CO", "1007"), "CO", "1007", "Bancolombia S.A.", null, false, Guid.NewGuid());
        stored.Update("Bancolombia S.A.", null, false, false, Guid.NewGuid());
        repository.Setup(x => x.FindByCodeAsync("CO", "1007", It.IsAny<CancellationToken>())).ReturnsAsync(stored);

        // Act
        await Service().SeedAsync(repository.Object, [new BankSeed("CO", "1007", "Bancolombia", "890903938", false)], CancellationToken.None);

        // Assert
        Assert.Equal(("Bancolombia S.A.", false, "890903938"), (stored.Name, stored.IsActive, stored.LegalId));
        repository.Verify(x => x.UpdateAsync(stored, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<BanksAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static BankSeedService Service() => new(Mock.Of<IServiceScopeFactory>(), new ConfigurationBuilder().Build(), Mock.Of<ILogger<BankSeedService>>());
}
