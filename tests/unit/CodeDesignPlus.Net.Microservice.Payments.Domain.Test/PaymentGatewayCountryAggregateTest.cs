using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// A gateway in the catalog of a country and a currency (pendings/792): its terms are data, with every amount in the
/// currency of the entry.
/// </summary>
public class PaymentGatewayCountryAggregateTest
{
    private static readonly Guid User = Guid.Parse("cc000000-0000-4000-8000-000000000003");

    [Fact]
    public void IdFor_SameGatewayCountryAndCurrency_IgnoresCase()
    {
        // Act
        var ids = (PaymentGatewayCountryAggregate.IdFor("Wompi", "co", "cop"), PaymentGatewayCountryAggregate.IdFor("WOMPI", "CO", "COP"));

        // Assert
        Assert.Equal(ids.Item1, ids.Item2);
    }

    [Fact]
    public void Create_ValidTerms_NormalizesCountryAndCurrency()
    {
        // Act
        var entry = PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "co", "cop", Terms(), User);

        // Assert
        Assert.Equal(("Wompi", "CO", "COP", 150_000L), (entry.Gateway, entry.Country, entry.Currency, entry.MinimumCollectAmount.Amount));
    }

    [Fact]
    public void Create_MinimumZero_Throws()
    {
        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "CO", "COP", Terms() with { MinimumCollectAmount = Money.FromLong(0, "COP") }, User));

        // Assert
        Assert.Equal(Errors.PaymentGatewayCountryMinimumMustBePositive.Code, exception.Code);
    }

    [Fact]
    public void Create_AmountInAnotherCurrency_Throws()
    {
        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "CO", "COP", Terms() with { MinimumPayoutAmount = Money.FromLong(100, "USD") }, User));

        // Assert
        Assert.Equal(Errors.PaymentGatewayCountryAmountsMustBeInItsCurrency.Code, exception.Code);
    }

    [Fact]
    public void Create_InstructionsOverHttp_Throws()
    {
        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "CO", "COP", Terms() with { InstructionsUrl = "http://docs.wompi.co" }, User));

        // Assert
        Assert.Equal(Errors.PaymentGatewayCountryInstructionsUrlIsInvalid.Code, exception.Code);
    }

    [Fact]
    public void Update_NotOffered_KeepsGatewayCountryAndCurrency()
    {
        // Arrange
        var entry = PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "CO", "COP", Terms(), User);

        // Act
        entry.Update(Terms() with { IsOffered = false }, User);

        // Assert
        Assert.Equal((false, "Wompi", "CO", "COP"), (entry.IsOffered, entry.Gateway, entry.Country, entry.Currency));
    }

    [Fact]
    public void Delete_Entry_IsSoftDeleted()
    {
        // Arrange
        var entry = PaymentGatewayCountryAggregate.Create(Guid.NewGuid(), "Wompi", "CO", "COP", Terms(), User);

        // Act
        entry.Delete(User);

        // Assert
        Assert.Equal((true, false), (entry.IsDeleted, entry.IsActive));
    }

    private static PaymentGatewayCountryTerms Terms() => new(
        true,
        ProviderFeeSchedule.Create(ProviderFeeRate.Create(265, Money.FromLong(70_000, "COP"), 1900), [new PaymentMethodFeeRate("BANCOLOMBIA_QR", ProviderFeeRate.Create(100, Money.FromLong(0, "COP"), 1900))]),
        ProviderFeeRate.Create(40, Money.FromLong(184_900, "COP"), 1900),
        Money.FromLong(150_000, "COP"),
        Money.FromLong(100, "COP"),
        "https://docs.wompi.co/docs/colombia/inicio-rapido/");
}
