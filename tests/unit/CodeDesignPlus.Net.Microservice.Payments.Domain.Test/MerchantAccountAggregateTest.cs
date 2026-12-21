using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// The collection account of a tenant: one per tenant, born without gateway, connected once and never holding a secret.
/// </summary>
public class MerchantAccountAggregateTest
{
    private static readonly Guid Tenant = Guid.Parse("bb000000-0000-4000-8000-000000000002");
    private static readonly Guid User = Guid.Parse("cc000000-0000-4000-8000-000000000003");

    [Fact]
    public void IdFor_SameTenant_IsAlwaysTheSame()
    {
        // Act
        var ids = (MerchantAccountAggregate.CreatePending(Tenant, "CO", User).Id, MerchantAccountAggregate.CreatePending(Tenant, "CO", User).Id);

        // Assert
        Assert.Equal(ids.Item1, ids.Item2);
    }

    [Fact]
    public void IdFor_Tenant_IsNotTheTenantId()
    {
        // Act
        var id = MerchantAccountAggregate.IdFor(Tenant);

        // Assert
        Assert.NotEqual(Tenant, id);
    }

    [Fact]
    public void CreatePending_NewTenant_HasNoGateway()
    {
        // Act
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);

        // Assert
        Assert.Equal((MerchantAccountStatus.PendingConnection, (string?)null), (account.Status, account.Provider));
    }

    [Fact]
    public void Connect_PendingAccount_TakesTheGatewayAndEnvironmentOfTheConnection()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);

        // Act
        account.Connect(Connection(), User);

        // Assert
        Assert.Equal((MerchantAccountStatus.Active, "Wompi", MerchantAccountEnvironment.Sandbox, "1111"), (account.Status, account.Provider, account.Environment, account.CollectCredentials!.Hints["privateKey"]));
    }

    [Fact]
    public void Connect_ActiveAccount_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.Connect(Connection(), User));

        // Assert
        Assert.Equal(Errors.MerchantAccountIsAlreadyConnected.Code, exception.Code);
    }

    [Fact]
    public void Connect_ConnectionWithoutGateway_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "PE", User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.Connect(Connection(gateway: ""), User));

        // Assert
        Assert.Equal(Errors.PaymentProviderIsRequired.Code, exception.Code);
    }

    [Fact]
    public void ReplaceKeys_AnotherGateway_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.ReplaceKeys(Connection(gateway: "OtherGateway"), User));

        // Assert
        Assert.Equal(Errors.MerchantAccountGatewayCannotChange.Code, exception.Code);
    }

    [Fact]
    public void ReplaceKeys_ConnectedPayouts_KeepsThem()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);
        account.ConnectPayouts(Payouts(), User);

        // Act
        account.ReplaceKeys(Connection(), User);

        // Assert
        Assert.True(account.PayoutsEnabled);
    }

    [Fact]
    public void Disconnect_ActiveAccount_ForgetsTheGatewayAndEveryCredential()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);
        account.ConnectPayouts(Payouts(), User);

        // Act
        account.Disconnect(User);

        // Assert
        Assert.Equal((MerchantAccountStatus.Disabled, (string?)null, (StoredCredentials?)null, (StoredCredentials?)null, (PayoutsSourceAccount?)null, false), (account.Status, account.Provider, account.CollectCredentials, account.PayoutsCredentials, account.PayoutsSourceAccount, account.PayoutsEnabled));
    }

    [Fact]
    public void ConnectPayouts_ActiveAccount_EnablesPayouts()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);

        // Act
        account.ConnectPayouts(Payouts(), User);

        // Assert
        Assert.Equal((true, "WOMPI_ACCOUNT"), (account.PayoutsEnabled, account.PayoutsSourceAccount!.Id));
    }

    [Fact]
    public void ConnectPayouts_PendingAccount_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.ConnectPayouts(Payouts(), User));

        // Assert
        Assert.Equal(Errors.MerchantAccountIsNotConnected.Code, exception.Code);
    }

    [Fact]
    public void ConnectPayouts_WithoutSourceAccount_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.ConnectPayouts(Payouts(sourceAccountId: " "), User));

        // Assert
        Assert.Equal(Errors.PayoutsSourceAccountIsRequired.Code, exception.Code);
    }

    [Fact]
    public void DisconnectPayouts_ConnectedPayouts_KeepsCollecting()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);
        account.ConnectPayouts(Payouts(), User);

        // Act
        account.DisconnectPayouts(User);

        // Assert
        Assert.Equal((MerchantAccountStatus.Active, false, (StoredCredentials?)null), (account.Status, account.PayoutsEnabled, account.PayoutsCredentials));
    }

    [Fact]
    public void DisconnectPayouts_WithoutPayouts_Throws()
    {
        // Arrange
        var account = MerchantAccountAggregate.CreatePending(Tenant, "CO", User);
        account.Connect(Connection(), User);

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => account.DisconnectPayouts(User));

        // Assert
        Assert.Equal(Errors.MerchantAccountPayoutsAreNotConnected.Code, exception.Code);
    }

    private static MerchantConnection Connection(string gateway = "Wompi") => new(gateway, MerchantAccountEnvironment.Sandbox, "Comercio SAS", StoredCredentials.Create(
        new Dictionary<string, string> { ["publicKey"] = "pub_test_tenant" },
        new Dictionary<string, string> { ["privateKey"] = "vault:v1:prv", ["eventsSecret"] = "vault:v1:evt", ["integritySecret"] = "vault:v1:int" },
        new Dictionary<string, string> { ["privateKey"] = "1111", ["eventsSecret"] = "2222", ["integritySecret"] = "3333" }));

    private static PayoutsConnection Payouts(string sourceAccountId = "WOMPI_ACCOUNT") => new(StoredCredentials.Create(
        null,
        new Dictionary<string, string> { ["payoutsUserPrincipalId"] = "vault:v1:upi", ["payoutsApiKey"] = "vault:v1:key", ["payoutsEventsSecret"] = "vault:v1:pev" },
        new Dictionary<string, string> { ["payoutsUserPrincipalId"] = "4444", ["payoutsApiKey"] = "5555", ["payoutsEventsSecret"] = "6666" }), new PayoutsSourceAccount(sourceAccountId, "AHORROS", "Bancolombia", "****7890"));
}
