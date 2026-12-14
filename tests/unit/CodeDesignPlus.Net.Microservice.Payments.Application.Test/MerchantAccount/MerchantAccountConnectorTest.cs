using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// Keys are validated before anything is encrypted, and only the last four characters of each secret are kept in clear.
/// </summary>
public class MerchantAccountConnectorTest
{
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private readonly Mock<IMerchantCredentialsProvider> validator = new();
    private readonly Mock<IMerchantSecretCipher> cipher = new();

    public MerchantAccountConnectorTest()
    {
        providers.Setup(x => x.GetCredentials("Wompi")).Returns(validator.Object);
        cipher.Setup(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>())).ReturnsAsync(new SealedSecrets("vault:v1:prv", "vault:v1:evt", "vault:v1:int", null, null));
        Validates(true, MerchantAccountEnvironment.Sandbox);
    }

    [Fact]
    public async Task ValidateAndStoreAsync_ValidKeys_KeepsOnlyTheLastFourOfEachSecret()
    {
        // Act
        var connection = await Connector().ValidateAndStoreAsync(TestData.PendingAccount(), Keys(), CancellationToken.None);

        // Assert
        Assert.Equal(("pub_test_tenant", "1111", "2222", "3333", "vault:v1:prv"), (connection.PublicKey, connection.PrivateKeyHint, connection.EventsSecretHint, connection.IntegritySecretHint, connection.Secrets.PrivateKey));
    }

    [Fact]
    public async Task ValidateAndStoreAsync_RejectedKeys_EncryptsNothing()
    {
        // Arrange
        Validates(false, MerchantAccountEnvironment.Sandbox);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateAndStoreAsync(TestData.PendingAccount(), Keys(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.MerchantKeysWereRejected.GetCode(), exception.Code);
        cipher.Verify(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAndStoreAsync_LiveKeysWhileTheConfigurationSaysSandbox_ConnectsTheAccountAsProduction()
    {
        // Arrange: the deployment's PaymentProviders:Environment is Sandbox and the tenant pastes live keys (pendings/660).
        Validates(true, MerchantAccountEnvironment.Production);

        // Act
        var connection = await Connector().ValidateAndStoreAsync(TestData.PendingAccount(), Keys(), CancellationToken.None);

        // Assert
        Assert.Equal(MerchantAccountEnvironment.Production, connection.Environment);
    }

    [Fact]
    public async Task ValidateAndStoreAsync_KeysOfMixedEnvironments_EncryptsNothing()
    {
        // Arrange
        validator.Setup(x => x.ValidateAsync("pub_test_tenant", It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MerchantValidation(false, MerchantAccountEnvironment.Sandbox, null, AppErrors.MerchantSecretsEnvironmentMismatch));

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateAndStoreAsync(TestData.PendingAccount(), Keys(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.MerchantKeysWereRejected.GetCode(), exception.Code);
        cipher.Verify(x => x.SealAsync(It.IsAny<Guid>(), It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAndStoreAsync_HalfThePayoutsCredentials_ThrowsBeforeValidating()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateAndStoreAsync(TestData.PendingAccount(), Keys() with { PayoutsApiKey = "api-key" }, CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PayoutsCredentialsAreIncomplete.GetCode(), exception.Code);
        validator.Verify(x => x.ValidateAsync(It.IsAny<string>(), It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAndStoreAsync_AccountWithoutProvider_ThrowsNoPaymentProviderForCountry()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Connector().ValidateAndStoreAsync(TestData.PendingAccount(provider: null), Keys(), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.NoPaymentProviderForCountry.GetCode(), exception.Code);
    }

    [Fact]
    public void ToString_Keys_PrintsNoSecret()
    {
        // Act
        var text = Keys().ToString() + new MerchantSecrets("prv_test_1111", "events_2222", "integrity_3333", "principal", "api").ToString();

        // Assert
        Assert.False(text.Contains("prv_test_1111", StringComparison.Ordinal) || text.Contains("events_2222", StringComparison.Ordinal) || text.Contains("integrity_3333", StringComparison.Ordinal) || text.Contains("api", StringComparison.Ordinal), text);
    }

    private void Validates(bool isValid, MerchantAccountEnvironment environment)
    {
        validator.Setup(x => x.ValidateAsync("pub_test_tenant", It.IsAny<MerchantSecrets>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MerchantValidation(isValid, environment, "Comercio SAS", isValid ? null : Errors.MerchantPrivateKeyWasRejected));
    }

    private MerchantAccountConnector Connector() => new(providers.Object, cipher.Object, Mock.Of<ILogger<MerchantAccountConnector>>());

    private static MerchantKeys Keys() => new("pub_test_tenant", "prv_test_1111", "events_2222", "integrity_3333", null, null, null);
}
