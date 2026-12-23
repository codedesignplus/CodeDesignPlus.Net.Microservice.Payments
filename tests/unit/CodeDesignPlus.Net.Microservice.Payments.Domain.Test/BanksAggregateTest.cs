using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// A bank of the catalog is keyed by its country and its clearing code, which never change (pendings/809).
/// </summary>
public class BanksAggregateTest
{
    private static readonly Guid User = Guid.Parse("3f2504e0-4f89-41d3-9a0c-0305e82c3301");

    [Fact]
    public void Create_NormalizesTheKeyAndPublishesItsCreation()
    {
        // Act
        var bank = BanksAggregate.Create(BanksAggregate.IdFor("co", "1051"), " co ", " 1051 ", " Banco Davivienda ", " 860034313 ", false, User);

        // Assert
        var created = Assert.IsType<BankCreatedDomainEvent>(Assert.Single(bank.GetAndClearEvents()));
        Assert.Equal(("CO", "1051", "Banco Davivienda", "860034313", true, "1051"), (bank.Country, bank.Code, bank.Name, bank.LegalId, bank.IsActive, created.Code));
    }

    [Fact]
    public void IdFor_SameKeyInAnyCase_GivesTheSameId()
    {
        // Act
        var lower = BanksAggregate.IdFor("co", "1007");
        var upper = BanksAggregate.IdFor(" CO", "1007 ");

        // Assert
        Assert.Equal(lower, upper);
    }

    [Fact]
    public void Create_WithoutCode_IsRejected()
    {
        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => BanksAggregate.Create(Guid.NewGuid(), "CO", " ", "Bancolombia", null, false, User));

        // Assert
        Assert.Equal(Errors.BankCodeIsRequired.Code, exception.Code);
    }

    [Fact]
    public void Update_Deactivates_KeepingTheCountryAndTheCode()
    {
        // Arrange
        var bank = BanksAggregate.Create(Guid.NewGuid(), "CO", "1507", "Nequi", null, true, User);

        // Act
        bank.Update("Nequi (Bancolombia)", "345544001", true, false, User);

        // Assert
        Assert.Equal(("CO", "1507", "Nequi (Bancolombia)", false), (bank.Country, bank.Code, bank.Name, bank.IsActive));
    }

    [Fact]
    public void CompleteFrom_LegalIdAlreadySet_IsNotOverwritten()
    {
        // Arrange
        var bank = BanksAggregate.Create(Guid.NewGuid(), "CO", "1007", "Bancolombia", "890903938", false, User);

        // Act
        var completed = bank.CompleteFrom("999999999");

        // Assert
        Assert.Equal((false, "890903938"), (completed, bank.LegalId));
    }

    [Fact]
    public void CompleteFrom_WithoutLegalId_TakesTheOneOfTheSeed()
    {
        // Arrange
        var bank = BanksAggregate.Create(Guid.NewGuid(), "CO", "1007", "Bancolombia", null, false, User);

        // Act
        var completed = bank.CompleteFrom("890903938");

        // Assert
        Assert.Equal((true, "890903938"), (completed, bank.LegalId));
    }
}
