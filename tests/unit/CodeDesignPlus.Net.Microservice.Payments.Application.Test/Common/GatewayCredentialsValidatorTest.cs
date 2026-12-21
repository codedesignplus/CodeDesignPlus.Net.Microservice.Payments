using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;

/// <summary>
/// The credentials a tenant pastes are checked against what its gateway declares before anyone asks the gateway about
/// them (pendings/660): none missing, none unknown, each with its format, and all of one environment.
/// </summary>
public class GatewayCredentialsValidatorTest
{
    private readonly IPaymentGateway gateway = TestGateway.Mock().Object;

    [Fact]
    public void Validate_TestCollectCredentials_AnswersSandboxAndTrimsThem()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input["publicKey"] = "  pub_test_tenant  ";

        // Act
        var validated = GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Collect, input);

        // Assert
        Assert.Equal((MerchantAccountEnvironment.Sandbox, "pub_test_tenant"), (validated.Environment, validated.Values.Find("publicKey")));
    }

    [Fact]
    public void Validate_CredentialTheGatewayDoesNotAskFor_IsRefused()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input["merchantId"] = "123";

        // Act
        var error = Assert.Throws<CodeDesignPlusException>(() => GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Collect, input));

        // Assert
        Assert.Equal(Errors.CredentialIsNotDeclared.GetCode(), error.Code);
    }

    [Fact]
    public void Validate_MissingCredential_IsRefused()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input.Remove("privateKey");

        // Act
        var error = Assert.Throws<CodeDesignPlusException>(() => GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Collect, input));

        // Assert
        Assert.Equal(Errors.CredentialIsMissing.GetCode(), error.Code);
    }

    [Fact]
    public void Validate_CredentialWithoutItsPrefix_IsRefused()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input["privateKey"] = "sk_live_1111";

        // Act
        var error = Assert.Throws<CodeDesignPlusException>(() => GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Collect, input));

        // Assert
        Assert.Equal(Errors.CredentialFormatIsInvalid.GetCode(), error.Code);
    }

    [Fact]
    public void Validate_TestAndLiveCredentialsMixed_IsRefused()
    {
        // Arrange
        var input = TestGateway.CollectInput();
        input["integritySecret"] = "prod_integrity_3333";

        // Act
        var error = Assert.Throws<CodeDesignPlusException>(() => GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Collect, input));

        // Assert
        Assert.Equal(Errors.CredentialsEnvironmentMismatch.GetCode(), error.Code);
    }

    [Fact]
    public void Validate_PayoutsCredentials_AnswerNoEnvironment()
    {
        // Act
        var validated = GatewayCredentialsValidator.Validate(gateway, GatewayCredentialGroup.Payouts, TestGateway.PayoutsInput());

        // Assert
        Assert.Equal(((MerchantAccountEnvironment?)null, 3), (validated.Environment, validated.Values.Keys.Count));
    }

    [Fact]
    public void Validate_GroupTheGatewayDoesNotHave_IsRefused()
    {
        // Arrange
        var collectOnly = TestGateway.Mock();
        collectOnly.SetupGet(x => x.Declaration).Returns(new PaymentGatewayDeclaration("Wompi", [.. TestGateway.Declaration.Credentials.Where(x => x.Group == GatewayCredentialGroup.Collect)]));

        // Act
        var error = Assert.Throws<CodeDesignPlusException>(() => GatewayCredentialsValidator.Validate(collectOnly.Object, GatewayCredentialGroup.Payouts, TestGateway.PayoutsInput()));

        // Assert
        Assert.Equal(Errors.PaymentGatewayHasNoSuchCredentials.GetCode(), error.Code);
    }
}
