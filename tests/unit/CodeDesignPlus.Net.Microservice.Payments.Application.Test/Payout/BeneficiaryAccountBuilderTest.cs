using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Payout;

/// <summary>
/// The bank of a beneficiary comes from the catalog of banks of its country, with or without a gateway, and its number is
/// stored sealed (pendings/660 B2.1, pendings/809).
/// </summary>
public class BeneficiaryAccountBuilderTest
{
    private readonly Mock<IBankRepository> banks = new();
    private readonly Mock<IBeneficiaryAccountNumbers> accountNumbers = new();

    public BeneficiaryAccountBuilderTest()
    {
        banks.Setup(x => x.FindByCodeAsync("CO", "1007", It.IsAny<CancellationToken>())).ReturnsAsync(BanksAggregate.Create(BanksAggregate.IdFor("CO", "1007"), "CO", "1007", "Bancolombia", "890903938", false, TestData.User));
        accountNumbers.Setup(x => x.SealAsync(TestData.Tenant, "04512345678", It.IsAny<CancellationToken>())).ReturnsAsync(("vault:v1:sealed", "•••• 5678"));
    }

    [Fact]
    public async Task BuildAsync_BankOfTheCatalog_KeepsItsCodeAndNameAndSealsTheNumber()
    {
        // Act
        var account = await Builder().BuildAsync(TestData.Tenant, Input("1007", "BANCOLOMBIA QA"), CancellationToken.None);

        // Assert
        Assert.Equal(("1007", "Bancolombia", "vault:v1:sealed", "•••• 5678"), (account.BankCode, account.BankName, account.SealedAccountNumber, account.AccountNumberHint));
    }

    [Fact]
    public async Task BuildAsync_GatewayIdOfTheBank_IsRejected()
    {
        // Act: the id of the gateway is not a code of the catalog.
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Builder().BuildAsync(TestData.Tenant, Input("fe0dc841-b057-4349-a6dc-a88d29d2605a"), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.BeneficiaryBankIsNotListed.GetCode(), exception.Code);
    }

    [Fact]
    public async Task BuildAsync_InactiveBankOfTheCatalog_IsRejected()
    {
        // Arrange
        var inactive = BanksAggregate.Create(BanksAggregate.IdFor("CO", "1047"), "CO", "1047", "Banco Mundo Mujer", null, false, TestData.User);
        inactive.Update("Banco Mundo Mujer", null, false, false, TestData.User);
        banks.Setup(x => x.FindByCodeAsync("CO", "1047", It.IsAny<CancellationToken>())).ReturnsAsync(inactive);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Builder().BuildAsync(TestData.Tenant, Input("1047"), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.BeneficiaryBankIsNotListed.GetCode(), exception.Code);
    }

    private static BeneficiaryAccountInput Input(string bankCode, string? bankName = null) => new(bankCode, bankName, AccountType.Savings, "04512345678", "31", "900123456", "Aseo SAS", true, null, "CO", "COP", null, null, null);

    private BeneficiaryAccountBuilder Builder() => new(banks.Object, accountNumbers.Object);
}
