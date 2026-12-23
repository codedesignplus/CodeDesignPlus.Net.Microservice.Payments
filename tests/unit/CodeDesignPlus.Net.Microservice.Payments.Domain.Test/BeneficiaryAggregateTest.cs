using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// An own account of the organization, where the balance of the collection account is sent, is held by the organization
/// itself and belongs to no user (pendings/660, B3.1).
/// </summary>
public class BeneficiaryAggregateTest
{
    private static readonly Guid Tenant = Guid.Parse("bb000000-0000-4000-8000-000000000002");

    /// <summary>
    /// An own account is registered as such.
    /// </summary>
    [Fact]
    public void Create_OwnAccount_IsMarkedAsOwn()
    {
        // Act
        var beneficiary = BeneficiaryAggregate.Create(Guid.NewGuid(), Tenant, null, Account(), isOwnAccount: true);

        // Assert
        Assert.True(beneficiary.IsOwnAccount);
    }

    /// <summary>
    /// An own account of a user would let a withdrawal reach someone else: it is refused.
    /// </summary>
    [Fact]
    public void Create_OwnAccountOfAUser_Throws()
    {
        // Act
        var exception = Record.Exception(() => BeneficiaryAggregate.Create(Guid.NewGuid(), Tenant, Guid.NewGuid(), Account(), isOwnAccount: true));

        // Assert
        Assert.Equal(Errors.OwnAccountBeneficiaryCannotBelongToAUser.GetCode(), Assert.IsType<CodeDesignPlusException>(exception).Code);
    }

    /// <summary>
    /// Without saying it, a beneficiary is a third party, as every one stored before the field.
    /// </summary>
    [Fact]
    public void Create_WithoutSayingIt_IsAThirdParty()
    {
        // Act
        var beneficiary = BeneficiaryAggregate.Create(Guid.NewGuid(), Tenant, null, Account());

        // Assert
        Assert.False(beneficiary.IsOwnAccount);
    }

    private static BeneficiaryBankAccount Account() => new("1051", "Davivienda", AccountType.Savings, "vault:v1:number", "•••• 6062", "NIT", "901234567", "Conjunto Prueba Giros", true, null, "CO", "COP", null, null, null);
}
