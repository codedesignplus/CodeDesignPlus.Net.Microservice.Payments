using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Microsoft.Extensions.Logging;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// Credentials are checked against what the gateway declares and with the gateway before anything is encrypted, the
/// gateway must be offered in the tenant's country, and only the last four characters of each secret are kept in clear.
/// </summary>
public class MerchantAccountConnectorTest
{
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private readonly Mock<IMerchantCredentialsProvider> validator = new();
    private readonly Mock<IPayoutProvider> payouts = new();
    private readonly Mock<IPaymentGatewayCountryRepository> catalog = new();
    private readonly Mock<IMerchantSecretCipher> cipher = new();

    public MerchantAccountConnectorTest()
    {
        var gateway = TestGateway.Mock();

        providers.Setup(x => x.FindGateway(It.Is<string?>(code => string.Equals(code, "Wompi", StringComparison.OrdinalIgnoreCase)))).Returns(gateway.Object);
        providers.Setup(x => x.GetCredentials("Wompi")).Returns(validator.Object);
        providers.Setup(x => x.GetPayouts("Wompi")).Returns(payouts.Object);
        catalog.Setup(x => x.GetOfferedByCountryAsync("CO", It.IsAny<CancellationToken>())).ReturnsAsync([TestData.WompiColombia()]);
        cipher.Setup(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, IReadOnlyDictionary<string, string> secrets, CancellationToken _) => secrets.ToDictionary(x => x.Key, x => $"vault:v1:{x.Key}"));
        Validates(true, MerchantAccountEnvironment.Sandbox);
    }

    [Fact]
    public async Task ValidateCollectAsync_ValidCredentials_KeepsThePublicOneAndOnlyTheLastFourOfEachSecret()
    {
        // Act
        var connection = await Connector().ValidateCollectAsync(TestData.PendingAccount(), "wompi", TestGateway.CollectInput(), CancellationToken.None);

        // Assert
        Assert.Equal(("Wompi", "pub_test_tenant", "1111", "2222", "3333", "vault:v1:privateKey", false), (connection.Provider, connection.Credentials.Values["publicKey"], connection.Credentials.Hints["privateKey"], connection.Credentials.Hints["eventsSecret"], connection.Credentials.Hints["integritySecret"], connection.Credentials.Sealed["privateKey"], connection.Credentials.Values.ContainsKey("privateKey")));
    }

    [Fact]
    public async Task ValidateCollectAsync_RejectedCredentials_EncryptsNothing()
    {
        // Arrange
        Validates(false, MerchantAccountEnvironment.Sandbox);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateCollectAsync(TestData.PendingAccount(), "Wompi", TestGateway.CollectInput(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.MerchantKeysWereRejected.GetCode(), exception.Code);
        cipher.Verify(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateCollectAsync_LiveCredentials_ConnectsTheAccountAsProduction()
    {
        // Arrange
        Validates(true, MerchantAccountEnvironment.Production);

        // Act
        var connection = await Connector().ValidateCollectAsync(TestData.PendingAccount(), "Wompi", TestGateway.CollectInput("prod"), CancellationToken.None);

        // Assert
        Assert.Equal(MerchantAccountEnvironment.Production, connection.Environment);
    }

    [Fact]
    public async Task ValidateCollectAsync_GatewayNotOfferedInTheCountry_ThrowsBeforeAskingTheGateway()
    {
        // Arrange
        catalog.Setup(x => x.GetOfferedByCountryAsync("CO", It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateCollectAsync(TestData.PendingAccount(), "Wompi", TestGateway.CollectInput(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PaymentGatewayIsNotOffered.GetCode(), exception.Code);
        validator.Verify(x => x.ValidateAsync(It.IsAny<CredentialValues>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateCollectAsync_GatewayWithoutAdapter_ThrowsNotSupported()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateCollectAsync(TestData.PendingAccount(), "Unknown", TestGateway.CollectInput(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PaymentProviderNotSupported.GetCode(), exception.Code);
    }

    [Fact]
    public async Task ValidateCollectAsync_MissingCredential_ThrowsBeforeAskingTheGateway()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input.Remove("integritySecret");

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateCollectAsync(TestData.PendingAccount(), "Wompi", input, CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.CredentialIsMissing.GetCode(), exception.Code);
        validator.Verify(x => x.ValidateAsync(It.IsAny<CredentialValues>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidatePayoutsAsync_ListedSourceAccount_KeepsItWithTheSealedCredentials()
    {
        // Arrange
        ListsSourceAccounts(MerchantAccountEnvironment.Sandbox);

        // Act
        var connection = await Connector().ValidatePayoutsAsync(TestData.ActiveAccount(), TestGateway.PayoutsInput(), "WOMPI_ACCOUNT", "COP", CancellationToken.None);

        // Assert
        Assert.Equal(("WOMPI_ACCOUNT", "5555", "vault:v1:payoutsApiKey", 0), (connection.SourceAccount.Id, connection.Credentials.Hints["payoutsApiKey"], connection.Credentials.Sealed["payoutsApiKey"], connection.Credentials.Values.Count));
    }

    [Fact]
    public async Task ValidatePayoutsAsync_BankAccountListedWithItsWholeNumber_KeepsOnlyItsLastFour()
    {
        // Arrange: an adapter that forgets to mask the number must not get it stored.
        ListsSourceAccounts(MerchantAccountEnvironment.Sandbox);

        // Act
        var connection = await Connector().ValidatePayoutsAsync(TestData.ActiveAccount(), TestGateway.PayoutsInput(), "bank-1", "COP", CancellationToken.None);

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.BankAccount, "•••• 9999"), (connection.SourceAccount.Kind, connection.SourceAccount.MaskedNumber));
    }

    [Fact]
    public async Task ValidatePayoutsAsync_SourceAccountNotListed_EncryptsNothing()
    {
        // Arrange
        ListsSourceAccounts(MerchantAccountEnvironment.Sandbox);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidatePayoutsAsync(TestData.ActiveAccount(), TestGateway.PayoutsInput(), "another-account", "COP", CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PayoutsSourceAccountIsNotListed.GetCode(), exception.Code);
        cipher.Verify(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListSourceAccountsAsync_LiveAccount_AsksInItsEnvironment()
    {
        // Arrange
        ListsSourceAccounts(MerchantAccountEnvironment.Production);

        // Act
        var options = await Connector().ListSourceAccountsAsync(TestData.ActiveAccount(environment: MerchantAccountEnvironment.Production), TestGateway.PayoutsInput(), "COP", CancellationToken.None);

        // Assert
        Assert.Equal(["WOMPI_ACCOUNT", "bank-1"], options.Select(x => x.Id));
    }

    [Fact]
    public async Task ListSourceAccountsAsync_PendingAccount_ThrowsNotConnected()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ListSourceAccountsAsync(TestData.PendingAccount(), TestGateway.PayoutsInput(), "COP", CancellationToken.None));

        // Assert
        Assert.Equal(Domain.Errors.MerchantAccountIsNotConnected.GetCode(), exception.Code);
    }

    [Fact]
    public void ToString_Credentials_PrintsNoSecret()
    {
        // Act
        var text = new CredentialValues(TestGateway.CollectInput()).ToString() + new MerchantCredentials("Wompi", MerchantAccountEnvironment.Sandbox, new CredentialValues(TestGateway.PayoutsInput()), null);

        // Assert
        Assert.False(text.Contains("prv_test_1111", StringComparison.Ordinal) || text.Contains("events_2222", StringComparison.Ordinal) || text.Contains("api-key-5555", StringComparison.Ordinal), text);
    }

    private void Validates(bool isValid, MerchantAccountEnvironment environment)
    {
        validator.Setup(x => x.ValidateAsync(It.IsAny<CredentialValues>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MerchantValidation(isValid, environment, "Comercio SAS", isValid ? null : AppErrors.MerchantPrivateKeyWasRejected));
    }

    private void ListsSourceAccounts(MerchantAccountEnvironment environment)
    {
        payouts.Setup(x => x.GetSourceAccountsAsync(environment, It.IsAny<CredentialValues>(), "COP", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new PayoutSourceAccountOption("WOMPI_ACCOUNT", PayoutsSourceAccountKind.GatewayWallet, null, null, null, PayoutSourceAccountStatus.Active, null, true),
                new PayoutSourceAccountOption("bank-1", PayoutsSourceAccountKind.BankAccount, "AHORROS", "Bancolombia", "9999999999", PayoutSourceAccountStatus.Active, null, false)
            ]);
    }

    private MerchantAccountConnector Connector() => new(providers.Object, catalog.Object, cipher.Object, Mock.Of<ILogger<MerchantAccountConnector>>());
}
