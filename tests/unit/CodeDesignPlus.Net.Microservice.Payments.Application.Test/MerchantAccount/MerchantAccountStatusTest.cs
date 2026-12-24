using System.Linq;
using System.Reflection;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccountStatus;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// Whoever follows the collection account without administering it sees where it stands and what it charges, and nothing of
/// its credentials: neither the value of a public key, nor the last characters of a secret, nor the URLs of the events.
/// </summary>
public class MerchantAccountStatusTest
{
    private readonly Mock<IMerchantAccountRepository> repository = new();
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private MerchantAccountAggregate? stored;

    public MerchantAccountStatusTest()
    {
        repository.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(() => stored);

        providers.Setup(x => x.CapabilitiesOf(It.Is<string?>(code => code == "Wompi"))).Returns([PaymentGatewayCapability.Collect, PaymentGatewayCapability.Payouts]);
        providers.Setup(x => x.CapabilitiesOf(It.Is<string?>(code => code != "Wompi"))).Returns([]);
    }

    /// <summary>
    /// A connected account with payouts tells its gateway, merchant, environment, status, rates and minimums, and its source
    /// account behind the mask.
    /// </summary>
    [Fact]
    public async Task Handle_ConnectedWithPayouts_TellsWhereItStands()
    {
        // Arrange
        stored = TestData.ActiveAccount(payoutsSourceAccountId: "bank-1");

        // Act
        var status = await Handler().Handle(new GetMerchantAccountStatusQuery(TestData.Tenant), CancellationToken.None);

        // Assert
        Assert.Equal(("Wompi", "Comercio SAS", (MerchantAccountEnvironment?)MerchantAccountEnvironment.Sandbox, MerchantAccountStatus.Active, true, true, "•••• 7890", PayoutsSourceAccountKind.BankAccount, true, true), (status.Provider, status.MerchantName, status.Environment, status.Status, status.FeeSchedule is not null, status.PayoutsEnabled, status.PayoutsSourceAccount!.MaskedNumber, status.PayoutsSourceAccount.Kind, status.PayoutFees.Count > 0, status.LastValidatedAt is not null));
    }

    /// <summary>
    /// Serialized as the API answers it, the status carries none of the credentials, hints or URLs the account has.
    /// </summary>
    [Fact]
    public async Task Handle_ConnectedWithPayouts_CarriesNoCredentialNorUrl()
    {
        // Arrange
        stored = TestData.ActiveAccount(payoutsSourceAccountId: "bank-1");

        // Act
        var json = JsonConvert.SerializeObject(await Handler().Handle(new GetMerchantAccountStatusQuery(TestData.Tenant), CancellationToken.None));

        // Assert
        string[] forbidden = ["pub_test_tenant", "publicKey", "nant", "cret", "1234", "4321", "9876", "vault:", "example.com", "bank-1"];

        Assert.DoesNotContain(forbidden, x => json.Contains(x, StringComparison.Ordinal));
    }

    /// <summary>
    /// A tenant without an account is waiting for its gateway.
    /// </summary>
    [Fact]
    public async Task Handle_TenantWithoutAccount_IsPendingConnection()
    {
        // Act
        var status = await Handler().Handle(new GetMerchantAccountStatusQuery(TestData.Tenant), CancellationToken.None);

        // Assert
        Assert.Equal((MerchantAccountStatus.PendingConnection, (string?)null, false), (status.Status, status.Provider, status.PayoutsEnabled));
    }

    /// <summary>
    /// The shape itself has no place for a credential, a hint or a URL: a field added later with one of those names fails here.
    /// </summary>
    [Fact]
    public void MerchantAccountStatusDto_Properties_NameNoCredentialNorUrl()
    {
        // Arrange
        string[] words = ["Credential", "Key", "Secret", "Hint", "Url", "Id"];
        var properties = new[] { typeof(MerchantAccountStatusDto), typeof(PayoutsSourceAccountStatusDto) }.SelectMany(x => x.GetProperties(BindingFlags.Public | BindingFlags.Instance)).Select(x => x.Name);

        // Act
        var leaking = properties.Where(name => words.Any(word => name.Contains(word, StringComparison.Ordinal))).ToList();

        // Assert
        Assert.Empty(leaking);
    }

    private GetMerchantAccountStatusQueryHandler Handler() => new(repository.Object, new MerchantAccountViews(TestData.Terms(), providers.Object, Options()));

    private static IOptions<PaymentProvidersOptions> Options() => Microsoft.Extensions.Options.Options.Create(new PaymentProvidersOptions
    {
        DefaultReturnUrl = new Uri("https://www.example.com/return"),
        EventsBaseUrl = new Uri("https://www.example.com/notify/")
    });
}
