using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Payout;

/// <summary>
/// The bank of a beneficiary comes from the list of the gateway the tenant pays through, and its number is stored sealed
/// (pendings/660, B2.1).
/// </summary>
public class BeneficiaryAccountBuilderTest
{
    private readonly Mock<IPayoutProvider> gateway = new();
    private readonly Mock<IPayoutConnections> connections = new();
    private readonly Mock<IBeneficiaryAccountNumbers> accountNumbers = new();

    public BeneficiaryAccountBuilderTest()
    {
        gateway.SetupGet(x => x.Code).Returns("Wompi");
        gateway.Setup(x => x.GetBanksAsync(It.IsAny<MerchantCredentials>(), It.IsAny<CancellationToken>())).ReturnsAsync([new PayoutBank("6e42-bancolombia", "BANCOLOMBIA")]);
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutConnection(TestData.ActiveAccount("WOMPI_ACCOUNT"), TestData.Credentials() with { PayoutsSourceAccountId = "WOMPI_ACCOUNT" }, gateway.Object));
        accountNumbers.Setup(x => x.SealAsync(TestData.Tenant, "04512345678", It.IsAny<CancellationToken>())).ReturnsAsync(("vault:v1:sealed", "•••• 5678"));
    }

    [Fact]
    public async Task BuildAsync_BankOfTheGatewayList_RemembersTheGatewayAndSealsTheNumber()
    {
        // Act
        var account = await Builder().BuildAsync(TestData.Tenant, Input("6e42-bancolombia"), CancellationToken.None);

        // Assert
        Assert.Equal(("Wompi", "BANCOLOMBIA", "vault:v1:sealed", "•••• 5678"), (account.Provider, account.BankName, account.SealedAccountNumber, account.AccountNumberHint));
    }

    [Fact]
    public async Task BuildAsync_BankNotInTheGatewayList_IsRejected()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Builder().BuildAsync(TestData.Tenant, Input("1007"), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.BeneficiaryBankIsNotListed.GetCode(), exception.Code);
    }

    [Fact]
    public async Task BuildAsync_WithoutPayoutsConnected_KeepsTheBankAsWrittenWithoutGateway()
    {
        // Arrange
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection?)null);

        // Act
        var account = await Builder().BuildAsync(TestData.Tenant, Input("1007"), CancellationToken.None);

        // Assert
        Assert.Equal(((string?)null, "Bancolombia"), (account.Provider, account.BankName));
    }

    private static BeneficiaryAccountInput Input(string bankCode) => new(bankCode, "Bancolombia", AccountType.Savings, "04512345678", "31", "900123456", "Aseo SAS", true, null, "CO", "COP", null, null, null);

    private BeneficiaryAccountBuilder Builder() => new(connections.Object, accountNumbers.Object);
}
