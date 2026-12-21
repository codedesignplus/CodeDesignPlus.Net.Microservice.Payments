using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.ValueObjects.User;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;

/// <summary>
/// Payments, accounts and credentials shared by the tests of the collection flow.
/// </summary>
internal static class TestData
{
    public static readonly Guid Tenant = Guid.Parse("bb000000-0000-4000-8000-000000000002");
    public static readonly Guid User = Guid.Parse("cc000000-0000-4000-8000-000000000003");

    public static CredentialValues Secrets() => new(new Dictionary<string, string> { ["privateKey"] = "prv_test_tenant", ["eventsSecret"] = "test_events_secret", ["integritySecret"] = "test_integrity_secret" });

    public static CredentialValues CollectCredentials() => new CredentialValues(new Dictionary<string, string> { ["publicKey"] = "pub_test_tenant" }).With(Secrets());

    public static MerchantCredentials Credentials() => new("Wompi", MerchantAccountEnvironment.Sandbox, CollectCredentials(), null);

    public static PaymentAggregate Payment(Guid? id = null, bool platformAccount = false)
    {
        var subTotal = Money.FromLong(100_000L, "COP");
        var tax = Money.FromLong(19_000L, "COP");
        var buyer = Buyer.CreateWithoutShipping(User, "Ana Restrepo", "3001112233", "ana@example.com", TypeDocument.Create("CC", "Cedula de ciudadania"), "1020304050");

        return PaymentAggregate.Create(id ?? Guid.NewGuid(), "Invoicing", Guid.NewGuid(), subTotal, tax, subTotal + tax, buyer, "Cuota de administración", "Wompi", platformAccount, platformAccount ? null : Tenant, User);
    }

    public static MerchantAccountAggregate PendingAccount() => MerchantAccountAggregate.CreatePending(Tenant, "CO", User);

    public static StoredCredentials StoredCollect() => StoredCredentials.Create(
        new Dictionary<string, string> { ["publicKey"] = "pub_test_tenant" },
        new Dictionary<string, string> { ["privateKey"] = "vault:v1:prv", ["eventsSecret"] = "vault:v1:evt", ["integritySecret"] = "vault:v1:int" },
        new Dictionary<string, string> { ["privateKey"] = "nant", ["eventsSecret"] = "cret", ["integritySecret"] = "cret" });

    public static StoredCredentials StoredPayouts() => StoredCredentials.Create(
        null,
        new Dictionary<string, string> { ["payoutsUserPrincipalId"] = "vault:v1:upi", ["payoutsApiKey"] = "vault:v1:key", ["payoutsEventsSecret"] = "vault:v1:pev" },
        new Dictionary<string, string> { ["payoutsUserPrincipalId"] = "1234", ["payoutsApiKey"] = "4321", ["payoutsEventsSecret"] = "9876" });

    public static MerchantAccountAggregate ActiveAccount(string? payoutsSourceAccountId = null, MerchantAccountEnvironment environment = MerchantAccountEnvironment.Sandbox)
    {
        var account = PendingAccount();

        account.Connect(new MerchantConnection("Wompi", environment, "Comercio SAS", StoredCollect()), User);

        if (payoutsSourceAccountId is not null)
        {
            account.ConnectPayouts(new PayoutsConnection(StoredPayouts(), PayoutsSourceAccount.Create(payoutsSourceAccountId, payoutsSourceAccountId == "WOMPI_ACCOUNT" ? PayoutsSourceAccountKind.GatewayWallet : PayoutsSourceAccountKind.BankAccount, "AHORROS", "Bancolombia", "****7890")), User);
        }

        account.GetAndClearEvents();

        return account;
    }

    /// <summary>
    /// A bank account of a beneficiary with its number already sealed.
    /// </summary>
    public static BeneficiaryBankAccount BankAccount(string documentType, string documentNumber, string holder, string? provider = null, string bankCode = "1007") => new(bankCode, "Bancolombia", AccountType.Savings, "vault:v1:number", "•••• 6789", documentType, documentNumber, holder, documentType == "NIT", null, provider, "CO", "COP", null, null, null);

    public static PaymentGatewayCountryAggregate WompiColombia(long minimumCollect = 150_000L) => PaymentGatewayCountryAggregate.Create(
        PaymentGatewayCountryAggregate.IdFor("Wompi", "CO", "COP"),
        "Wompi",
        "CO",
        "COP",
        new PaymentGatewayCountryTerms(
            true,
            ProviderFeeSchedule.Create(ProviderFeeRate.Create(265, Money.FromLong(70_000L, "COP"), 1900), [new PaymentMethodFeeRate("BANCOLOMBIA_QR", ProviderFeeRate.Create(100, Money.FromLong(0, "COP"), 1900))]),
            ProviderFeeRate.Create(40, Money.FromLong(184_900L, "COP"), 1900),
            Money.FromLong(minimumCollect, "COP"),
            Money.FromLong(100L, "COP"),
            "https://docs.wompi.co/docs/colombia/inicio-rapido/"),
        User);

    /// <summary>
    /// The catalog of gateways with the given entries; without any, Wompi in Colombia.
    /// </summary>
    public static Mock<IPaymentGatewayCountryRepository> Catalog(params PaymentGatewayCountryAggregate[] entries) => CatalogOf(entries.Length == 0 ? [WompiColombia()] : [.. entries]);

    /// <summary>
    /// A catalog of gateways without any entry.
    /// </summary>
    public static PaymentGatewayTerms NoTerms() => new(CatalogOf([]).Object);

    /// <summary>
    /// A factory of gateways that knows none.
    /// </summary>
    public static IPaymentProviderFactory NoGateways()
    {
        var providers = new Mock<IPaymentProviderFactory>();

        providers.Setup(x => x.CapabilitiesOf(It.IsAny<string?>())).Returns([]);
        providers.Setup(x => x.GetGateways()).Returns([]);

        return providers.Object;
    }

    private static Mock<IPaymentGatewayCountryRepository> CatalogOf(List<PaymentGatewayCountryAggregate> all)
    {
        var catalog = new Mock<IPaymentGatewayCountryRepository>();

        catalog.Setup(x => x.GetByGatewayAndCountryAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string gateway, string country, CancellationToken _) => [.. all.Where(x => string.Equals(x.Gateway, gateway, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Country, country, StringComparison.OrdinalIgnoreCase))]);
        catalog.Setup(x => x.GetByGatewayAndCurrencyAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string gateway, string currency, CancellationToken _) => [.. all.Where(x => string.Equals(x.Gateway, gateway, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase))]);
        catalog.Setup(x => x.GetOfferedByCountryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string country, CancellationToken _) => [.. all.Where(x => x.IsOffered && string.Equals(x.Country, country, StringComparison.OrdinalIgnoreCase))]);

        return catalog;
    }

    /// <summary>
    /// The terms of the catalog with the given entries.
    /// </summary>
    public static PaymentGatewayTerms Terms(params PaymentGatewayCountryAggregate[] entries) => new(Catalog(entries).Object);
}
