using System.Linq;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccountPayouts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Mongo.Extensions;
using CodeDesignPlus.Net.ValueObjects.Location;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.MerchantAccount;

/// <summary>
/// A secret pasted by the tenant never reaches the document Mongo stores nor a log line in clear: only the Vault's
/// ciphertext and the last four characters.
/// </summary>
public class SecretsNeverInClearTest
{
    // Probes: long and unmistakable, so finding one anywhere is the leak. Their last four characters are the hints.
    private const string PrivateKey = "prv_test_PRIVATE-PROBE-660-zz11";
    private const string EventsSecret = "test_events_EVENTS-PROBE-660-zz22";
    private const string IntegritySecret = "test_integrity_INTEGRITY-PROBE-660-zz33";
    private const string PayoutsApiKey = "PAYOUTS-APIKEY-PROBE-660-zz44";
    private const string PayoutsPrincipal = "PAYOUTS-PRINCIPAL-PROBE-660-zz55";
    private const string PayoutsEventsSecret = "PAYOUTS-EVENTS-PROBE-660-zz66";

    private static readonly string[] Probes = ["PRIVATE-PROBE", "EVENTS-PROBE", "INTEGRITY-PROBE", "APIKEY-PROBE", "PRINCIPAL-PROBE", "PAYOUTS-EVENTS-PROBE"];

    private readonly CapturingLogger<MerchantAccountConnector> connectorLog = new();
    private readonly Mock<IMerchantAccountRepository> repository = new();
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private readonly Mock<IMerchantCredentialsProvider> validator = new();
    private readonly Mock<IPayoutProvider> payouts = new();
    private readonly Mock<IPaymentGatewayCountryRepository> catalog = new();
    private MerchantAccountAggregate? stored;

    public SecretsNeverInClearTest()
    {
        MongoSerializerRegistration.RegisterSerializers();

        providers.Setup(x => x.FindGateway(It.Is<string?>(code => string.Equals(code, "Wompi", StringComparison.OrdinalIgnoreCase)))).Returns(TestGateway.Mock().Object);
        providers.Setup(x => x.GetCredentials("Wompi")).Returns(validator.Object);
        providers.Setup(x => x.GetPayouts("Wompi")).Returns(payouts.Object);
        catalog.Setup(x => x.GetOfferedByCountryAsync("CO", It.IsAny<CancellationToken>())).ReturnsAsync([TestData.WompiColombia()]);
        payouts.Setup(x => x.GetSourceAccountsAsync(It.IsAny<MerchantAccountEnvironment>(), It.IsAny<CredentialValues>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new PayoutSourceAccountOption("WOMPI_ACCOUNT", PayoutsSourceAccountKind.GatewayWallet, null, null, null, PayoutSourceAccountStatus.Active, null, true)]);

        repository.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(() => stored);
        repository
            .Setup(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<MerchantAccountAggregate>>>(), It.IsAny<Func<MerchantAccountAggregate, bool>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<Task<MerchantAccountAggregate>>, Func<MerchantAccountAggregate, bool>, CancellationToken>(async (load, mutate, _) =>
            {
                var entity = await load();

                mutate(entity);
                stored = entity;

                return true;
            });
    }

    [Fact]
    public async Task Connect_StoredDocument_HasNoSecretInClear()
    {
        // Arrange
        Validates(true);

        // Act
        await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        var document = stored!.ToBsonDocument().ToJson();
        Assert.False(Probes.Any(probe => document.Contains(probe, StringComparison.Ordinal)), document);
    }

    [Fact]
    public async Task ConnectPayouts_StoredDocument_HasNoSecretInClear()
    {
        // Arrange
        Validates(true);
        await Handler().Handle(Command(), CancellationToken.None);

        // Act
        await PayoutsHandler().Handle(new ConnectMerchantAccountPayoutsCommand(new Dictionary<string, string> { ["payoutsUserPrincipalId"] = PayoutsPrincipal, ["payoutsApiKey"] = PayoutsApiKey, ["payoutsEventsSecret"] = PayoutsEventsSecret }, "WOMPI_ACCOUNT"), CancellationToken.None);

        // Assert
        var document = stored!.ToBsonDocument().ToJson();
        Assert.False(!document.Contains("zz66", StringComparison.Ordinal) || Probes.Any(probe => document.Contains(probe, StringComparison.Ordinal)), document);
    }

    [Fact]
    public async Task Connect_StoredDocument_KeepsTheCiphertextAndTheHints()
    {
        // Arrange: the test of the test; an empty document would pass the one above.
        Validates(true);

        // Act
        await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        var document = stored!.ToBsonDocument().ToJson();
        Assert.True(document.Contains("vault:v1:", StringComparison.Ordinal) && document.Contains("zz11", StringComparison.Ordinal), document);
    }

    [Fact]
    public async Task Connect_RejectedKeys_LogNoSecretInClear()
    {
        // Arrange
        Validates(false);

        // Act
        await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await Handler().Handle(Command(), CancellationToken.None));

        // Assert
        Assert.False(connectorLog.Lines.Count == 0 || Probes.Any(probe => connectorLog.Lines.Any(line => line.Contains(probe, StringComparison.Ordinal))), string.Join("\n", connectorLog.Lines));
    }

    private void Validates(bool isValid)
    {
        // The reason echoes nothing the tenant pasted, as the real adapter does.
        validator.Setup(x => x.ValidateAsync(It.IsAny<CredentialValues>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MerchantValidation(isValid, MerchantAccountEnvironment.Sandbox, "Comercio SAS", isValid ? null : AppErrors.MerchantPrivateKeyWasRejected));
    }

    private ConnectMerchantAccountCommandHandler Handler() => new(repository.Object, Connector(), Views(), User(), Tenant(), Mock.Of<IPubSub>(), Mock.Of<IMerchantSecretsCache>());

    private ConnectMerchantAccountPayoutsCommandHandler PayoutsHandler() => new(repository.Object, Connector(), Views(), User(), Tenant(), Mock.Of<IPubSub>(), Mock.Of<IMerchantSecretsCache>());

    private MerchantAccountConnector Connector() => new(providers.Object, catalog.Object, new FakeCipher(), connectorLog);

    private static IMerchantAccountViews Views()
    {
        var views = new Mock<IMerchantAccountViews>();

        views.Setup(x => x.ViewAsync(It.IsAny<MerchantAccountAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MerchantAccountDto());

        return views.Object;
    }

    private static IUserContext User()
    {
        var user = new Mock<IUserContext>();
        user.SetupGet(x => x.Tenant).Returns(TestData.Tenant);
        user.SetupGet(x => x.IdUser).Returns(TestData.User);

        return user.Object;
    }

    private static Security.Abstractions.ITenant Tenant()
    {
        var currency = CodeDesignPlus.Net.ValueObjects.Financial.Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", 2, 170);

        var tenant = new Mock<Security.Abstractions.ITenant>();
        tenant.SetupGet(x => x.Country).Returns(Country.Create(Guid.NewGuid(), "Colombia", "CO", "COL", 170, "+57", "America/Bogota", currency));
        tenant.SetupGet(x => x.Currency).Returns(currency);

        return tenant.Object;
    }

    private static ConnectMerchantAccountCommand Command() => new("Wompi", new Dictionary<string, string> { ["publicKey"] = "pub_test_tenant", ["privateKey"] = PrivateKey, ["eventsSecret"] = EventsSecret, ["integritySecret"] = IntegritySecret });

    /// <summary>
    /// Stands for the Vault: the ciphertext is opaque and does not contain the secret.
    /// </summary>
    private sealed class FakeCipher : IMerchantSecretCipher
    {
        public Task<Dictionary<string, string>> SealAsync(Guid tenant, IReadOnlyDictionary<string, string> secrets, CancellationToken cancellationToken)
        {
            static string Seal(string value) => "vault:v1:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

            return Task.FromResult(secrets.ToDictionary(x => x.Key, x => Seal(x.Value)));
        }

        public Task<CredentialValues> OpenAsync(Guid tenant, IReadOnlyDictionary<string, string> ciphertexts, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>
    /// Keeps every formatted line and every structured value, which is what reaches the observability backend.
    /// </summary>
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Lines.Add(formatter(state, exception));

            if (state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                Lines.AddRange(values.Select(x => $"{x.Key}={x.Value}"));
            }
        }
    }
}
