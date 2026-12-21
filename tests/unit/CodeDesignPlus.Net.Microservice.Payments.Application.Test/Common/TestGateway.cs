using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;

/// <summary>
/// A gateway shaped like Wompi: four collection credentials that tell their environment by their prefix, three payouts
/// credentials without format.
/// </summary>
internal static class TestGateway
{
    public static readonly PaymentGatewayDeclaration Declaration = new("Wompi",
    [
        new GatewayCredential("publicKey", GatewayCredentialGroup.Collect, false, true, "pub_test_", "pub_prod_", null, 256),
        new GatewayCredential("privateKey", GatewayCredentialGroup.Collect, true, true, "prv_test_", "prv_prod_", null, 256),
        new GatewayCredential("eventsSecret", GatewayCredentialGroup.Collect, true, true, "test_events_", "prod_events_", null, 256),
        new GatewayCredential("integritySecret", GatewayCredentialGroup.Collect, true, true, "test_integrity_", "prod_integrity_", null, 256),
        new GatewayCredential("payoutsUserPrincipalId", GatewayCredentialGroup.Payouts, true, false, null, null, null, 256),
        new GatewayCredential("payoutsApiKey", GatewayCredentialGroup.Payouts, true, false, null, null, null, 256),
        new GatewayCredential("payoutsEventsSecret", GatewayCredentialGroup.Payouts, true, false, null, null, null, 256)
    ]);

    public static Mock<IPaymentGateway> Mock()
    {
        var gateway = new Mock<IPaymentGateway>();

        gateway.SetupGet(x => x.Code).Returns("Wompi");
        gateway.SetupGet(x => x.Declaration).Returns(Declaration);
        gateway.Setup(x => x.TextsIn(It.IsAny<string?>())).Returns(new GatewayTexts("Wompi", null, new Dictionary<GatewayCredentialGroup, GatewayGroupTexts>(), new Dictionary<string, GatewayCredentialTexts>
        {
            ["publicKey"] = new("Llave pública", null, []),
            ["privateKey"] = new("Llave privada", null, [])
        }));

        return gateway;
    }

    public static Dictionary<string, string> CollectInput(string environment = "test") => new()
    {
        ["publicKey"] = $"pub_{environment}_tenant",
        ["privateKey"] = $"prv_{environment}_1111",
        ["eventsSecret"] = $"{environment}_events_2222",
        ["integritySecret"] = $"{environment}_integrity_3333"
    };

    public static Dictionary<string, string> PayoutsInput() => new()
    {
        ["payoutsUserPrincipalId"] = "principal-4444",
        ["payoutsApiKey"] = "api-key-5555",
        ["payoutsEventsSecret"] = "payouts-events-6666"
    };
}
