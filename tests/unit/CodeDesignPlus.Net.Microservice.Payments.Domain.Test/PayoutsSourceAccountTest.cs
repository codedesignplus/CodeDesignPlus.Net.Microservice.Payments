using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// The account the payouts leave from never keeps the whole number of a bank account, and the gateway's own balance keeps
/// no bank, type nor number (pendings/660).
/// </summary>
public class PayoutsSourceAccountTest
{
    [Theory]
    [InlineData("9999999999", "•••• 9999")]
    [InlineData("****7890", "•••• 7890")]
    [InlineData("•••• 7890", "•••• 7890")]
    [InlineData("123", "•••• 123")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void MaskNumber_Number_KeepsOnlyTheLastFour(string? number, string? expected)
    {
        // Act
        var masked = PayoutsSourceAccount.MaskNumber(number);

        // Assert
        Assert.Equal(expected, masked);
    }

    [Fact]
    public void Create_BankAccountWithItsWholeNumber_MasksIt()
    {
        // Act
        var account = PayoutsSourceAccount.Create("bank-1", PayoutsSourceAccountKind.BankAccount, "AHORROS", "Bancolombia", "9999999999");

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.BankAccount, "AHORROS", "Bancolombia", "•••• 9999"), (account.Kind, account.AccountType, account.BankName, account.MaskedNumber));
    }

    [Fact]
    public void Create_GatewayWallet_KeepsNoBankTypeNorNumber()
    {
        // Act
        var account = PayoutsSourceAccount.Create("WOMPI_ACCOUNT", PayoutsSourceAccountKind.GatewayWallet, "AHORROS", "wompi", "0000");

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.GatewayWallet, (string?)null, (string?)null, (string?)null), (account.Kind, account.AccountType, account.BankName, account.MaskedNumber));
    }
}
