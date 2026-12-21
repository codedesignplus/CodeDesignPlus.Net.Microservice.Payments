using System.Security.Cryptography;
using System.Text;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Services.Wompi;

/// <summary>
/// Connecting the payments to third parties of a Wompi account (pendings/660): the three credentials are asked to Wompi
/// in the environment of the account, the source accounts are offered with Wompi's own suggested, and the payouts events
/// are verified with the payouts events secret.
/// </summary>
public class WompiPayoutsConnectionTest
{
    private const string PayoutsEventsSecret = "payouts-events-6666";

    private readonly Mock<IWompiClient> client = new();

    private static readonly CredentialValues Payouts = new(new Dictionary<string, string>
    {
        [WompiCredentialKeys.PayoutsUserPrincipalId] = "principal-4444",
        [WompiCredentialKeys.PayoutsApiKey] = "api-key-5555",
        [WompiCredentialKeys.PayoutsEventsSecret] = PayoutsEventsSecret
    });

    [Fact]
    public async Task GetSourceAccountsAsync_AcceptedCredentials_SuggestsTheWompiAccount()
    {
        // Arrange
        client.Setup(x => x.GetPayoutAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new WompiPayoutAccount { Id = "WOMPI_ACCOUNT", AccountType = "WOMPI", Status = "ACTIVE" },
            new WompiPayoutAccount { Id = "acc-1", AccountType = "AHORROS", Number = "****1234", Status = "ACTIVE" }
        ]);

        // Act
        var accounts = await Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, "COP", CancellationToken.None);

        // Assert
        Assert.Equal(["WOMPI_ACCOUNT"], accounts.Where(x => x.IsSuggested).Select(x => x.Id));
    }

    [Fact]
    public async Task GetSourceAccountsAsync_WompiBalance_IsTheGatewayWalletWithoutBankTypeNorNumber()
    {
        // Arrange: Wompi lists its own balance with the bank «wompi» and the type AHORROS.
        ListsWalletAndBank();

        // Act
        var wallet = (await Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, "COP", CancellationToken.None)).Single(x => x.Id == "WOMPI_ACCOUNT");

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.GatewayWallet, (string?)null, (string?)null, (string?)null, PayoutSourceAccountStatus.Active), (wallet.Kind, wallet.AccountType, wallet.BankName, wallet.MaskedNumber, wallet.Status));
    }

    [Fact]
    public async Task GetSourceAccountsAsync_BankAccountWithItsWholeNumber_ShowsOnlyItsLastFour()
    {
        // Arrange
        ListsWalletAndBank();

        // Act
        var bank = (await Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, "COP", CancellationToken.None)).Single(x => x.Id == "acc-1");

        // Assert
        Assert.Equal((PayoutsSourceAccountKind.BankAccount, "AHORROS", "Bancolombia", "•••• 9999"), (bank.Kind, bank.AccountType, bank.BankName, bank.MaskedNumber));
    }

    [Theory]
    [InlineData("ACTIVE", PayoutSourceAccountStatus.Active)]
    [InlineData("INACTIVE", PayoutSourceAccountStatus.Inactive)]
    [InlineData("BLOCKED", PayoutSourceAccountStatus.Inactive)]
    [InlineData("PENDING_VALIDATION", PayoutSourceAccountStatus.Unknown)]
    [InlineData(null, PayoutSourceAccountStatus.Unknown)]
    public async Task GetSourceAccountsAsync_WompiStatus_IsNormalized(string? status, PayoutSourceAccountStatus expected)
    {
        // Arrange
        client.Setup(x => x.GetPayoutAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, It.IsAny<CancellationToken>())).ReturnsAsync([new WompiPayoutAccount { Id = "acc-1", AccountType = "AHORROS", Number = "9999999999", Status = status }]);

        // Act
        var account = Assert.Single(await Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, "COP", CancellationToken.None));

        // Assert
        Assert.Equal(expected, account.Status);
    }

    [Fact]
    public async Task GetSourceAccountsAsync_CredentialsOfTheOtherEnvironment_SaysSo()
    {
        // Arrange: a sandbox account with the payouts credentials of production.
        client.Setup(x => x.GetPayoutAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<WompiPayoutAccount>?)null);
        client.Setup(x => x.GetPayoutAccountsAsync(MerchantAccountEnvironment.Production, Payouts, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var error = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, "COP", CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PayoutsCredentialsAreFromOtherEnvironment.GetCode(), error.Code);
    }

    [Fact]
    public async Task GetSourceAccountsAsync_CredentialsRejectedInBothEnvironments_AreRejected()
    {
        // Arrange
        client.Setup(x => x.GetPayoutAccountsAsync(It.IsAny<MerchantAccountEnvironment>(), Payouts, It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<WompiPayoutAccount>?)null);

        // Act
        var error = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Provider().GetSourceAccountsAsync(MerchantAccountEnvironment.Production, Payouts, "COP", CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PayoutsCredentialsWereRejected.GetCode(), error.Code);
    }

    [Fact]
    public void IsAuthenticPayoutEvent_ChecksumOfTheHeaderSignedWithThePayoutsSecret_IsAccepted()
    {
        // Arrange
        var (body, checksum) = PayoutEvent(PayoutsEventsSecret);

        // Act
        var authentic = Provider().IsAuthenticPayoutEvent(body, checksum, Credentials());

        // Assert
        Assert.True(authentic);
    }

    [Fact]
    public void IsAuthenticPayoutEvent_SignedWithTheCollectionEventsSecret_IsRejected()
    {
        // Arrange: the collection secret signs the payments, never the payouts.
        var (body, checksum) = PayoutEvent("test_events_2222");

        // Act
        var authentic = Provider().IsAuthenticPayoutEvent(body, checksum, Credentials());

        // Assert
        Assert.False(authentic);
    }

    [Fact]
    public void IsAuthenticPayoutEvent_AccountWithoutPayouts_IsRejected()
    {
        // Arrange
        var (body, checksum) = PayoutEvent(PayoutsEventsSecret);

        // Act
        var authentic = Provider().IsAuthenticPayoutEvent(body, checksum, Credentials(withPayouts: false));

        // Assert
        Assert.False(authentic);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    [InlineData("pt")]
    [InlineData("fr")]
    public void TextsIn_EveryLanguage_LabelsEveryDeclaredCredential(string language)
    {
        // Arrange
        var provider = Provider();

        // Act
        var texts = provider.TextsIn(language);

        // Assert
        Assert.All(provider.Declaration.Credentials, credential => Assert.False(string.IsNullOrWhiteSpace(texts.Credentials.GetValueOrDefault(credential.Key)?.Label), credential.Key));
    }

    private void ListsWalletAndBank()
    {
        client.Setup(x => x.GetPayoutAccountsAsync(MerchantAccountEnvironment.Sandbox, Payouts, It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new WompiPayoutAccount { Id = "WOMPI_ACCOUNT", AccountType = "AHORROS", Number = "WOMPI_ACCOUNT", Status = "ACTIVE", Bank = new WompiBankReference { Code = "wompi", Name = "wompi" } },
            new WompiPayoutAccount { Id = "acc-1", AccountType = "AHORROS", Number = "9999999999", Status = "ACTIVE", Bank = new WompiBankReference { Code = "1007", Name = "Bancolombia" } }
        ]);
    }

    private static MerchantCredentials Credentials(bool withPayouts = true)
    {
        var values = new Dictionary<string, string> { [WompiCredentialKeys.PublicKey] = "pub_test_tenant", [WompiCredentialKeys.EventsSecret] = "test_events_2222" };

        if (withPayouts)
        {
            values[WompiCredentialKeys.PayoutsEventsSecret] = PayoutsEventsSecret;
        }

        return new MerchantCredentials("Wompi", MerchantAccountEnvironment.Sandbox, new CredentialValues(values), "WOMPI_ACCOUNT");
    }

    private static (string Body, string Checksum) PayoutEvent(string secret)
    {
        var checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("payout-1APPROVED1765400000" + secret)));

        var body = $$"""
            {
              "event": "payout.updated",
              "data": { "payout": { "id": "payout-1", "reference": "aa000000-0000-4000-8000-000000000001", "status": "APPROVED" } },
              "signature": { "properties": ["payout.id", "payout.status"], "checksum": "{{checksum}}" },
              "timestamp": 1765400000
            }
            """;

        return (body, checksum);
    }

    private WompiProvider Provider() => new(client.Object, Mock.Of<ICurrencyGrpc>(), Options.Create(new WompiOptions { CheckoutUrl = new Uri("https://checkout.wompi.co/p/") }), Mock.Of<ILogger<WompiProvider>>());
}
