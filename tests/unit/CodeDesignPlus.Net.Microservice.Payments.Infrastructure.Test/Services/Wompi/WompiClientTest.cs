using System.Net;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Services.Wompi;

/// <summary>
/// Every call for a collection account goes to the API of that account's environment, whatever the rest of the
/// deployment uses (pendings/660): test and live accounts live side by side.
/// </summary>
public class WompiClientTest
{
    private const string SandboxRoot = "https://sandbox.example.com/v1/";
    private const string ProductionRoot = "https://production.example.com/v1/";
    private const string PayoutsSandboxRoot = "https://payouts-sandbox.example.com/v1/";
    private const string PayoutsProductionRoot = "https://payouts-production.example.com/v1/";

    private readonly RecordingHandler handler = new();

    public static TheoryData<string, string> Keys => new()
    {
        { "prv_test_tenant", SandboxRoot },
        { "prv_prod_tenant", ProductionRoot }
    };

    [Theory]
    [MemberData(nameof(Keys))]
    public async Task GetTransactionsByReferenceAsync_AccountKey_CallsTheApiOfItsEnvironment(string privateKey, string root)
    {
        // Arrange
        handler.Answer = """{"data":[]}""";

        // Act
        await Client().GetTransactionsByReferenceAsync(privateKey, "ref-1", CancellationToken.None);

        // Assert
        Assert.StartsWith(root, handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public async Task GetTransactionAsync_AccountKey_CallsTheApiOfItsEnvironment(string privateKey, string root)
    {
        // Arrange
        handler.Answer = """{"data":{"id":"1-2-3","status":"APPROVED"}}""";

        // Act
        await Client().GetTransactionAsync(privateKey, "1-2-3", CancellationToken.None);

        // Assert
        Assert.StartsWith(root, handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public async Task GetDisbursementsAsync_AccountKey_CallsTheApiOfItsEnvironment(string privateKey, string root)
    {
        // Arrange
        handler.Answer = """{"data":[],"meta":{"total_results":0}}""";

        // Act
        await Client().GetDisbursementsAsync(privateKey, new LocalDate(2026, 12, 1), new LocalDate(2026, 12, 14), CancellationToken.None);

        // Assert
        Assert.StartsWith(root + "disbursements", handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public async Task IsPrivateKeyAcceptedAsync_AccountKey_CallsTheApiOfItsEnvironment(string privateKey, string root)
    {
        // Arrange
        handler.Answer = """{"data":[]}""";

        // Act
        await Client().IsPrivateKeyAcceptedAsync(privateKey, CancellationToken.None);

        // Assert
        Assert.StartsWith(root, handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pub_test_tenant", SandboxRoot)]
    [InlineData("pub_prod_tenant", ProductionRoot)]
    public async Task GetMerchantAsync_AccountKey_CallsTheApiOfItsEnvironment(string publicKey, string root)
    {
        // Arrange
        handler.Answer = """{"data":{"name":"Comercio","active":true}}""";

        // Act
        await Client().GetMerchantAsync(publicKey, CancellationToken.None);

        // Assert
        Assert.StartsWith(root, handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MerchantAccountEnvironment.Sandbox, PayoutsSandboxRoot)]
    [InlineData(MerchantAccountEnvironment.Production, PayoutsProductionRoot)]
    public async Task GetBanksAsync_AccountEnvironment_CallsThePayoutsApiOfThatEnvironment(MerchantAccountEnvironment environment, string root)
    {
        // Arrange
        handler.Answer = """{"data":[]}""";
        var credentials = WompiCredentials.Of(environment, WompiCredentials.Values("pub_x", "prv_x", "events", "integrity", "principal", "api-key"), "source");

        // Act
        await Client().GetBanksAsync(credentials, CancellationToken.None);

        // Assert
        Assert.StartsWith(root, handler.Requests.Single().ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetBanksAsync_AchCodeAsANumber_IsReadAsTheClearingCode()
    {
        // Arrange: GET /banks of the sandbox on 22-dic-2026, Davivienda (pendings/809).
        handler.Answer = """{"data":[{"id":"b38b9c92-e44d-4831-b74f-e3a517c75b4e","name":"Banco Davivienda SA","code":"BANCO_DAVIVIENDA","achCode":1051,"legalId":"860034313","bancolombiaCode":5895142,"isElectronicDeposit":false}]}""";

        // Act
        var bank = Assert.Single(await Client().GetBanksAsync(PayoutsCredentials(), CancellationToken.None));

        // Assert
        Assert.Equal(("b38b9c92-e44d-4831-b74f-e3a517c75b4e", "1051"), (bank.Id, bank.AchCode));
    }

    [Fact]
    public async Task CreatePayoutAsync_BatchCreated_ReadsItsIdFromPayoutId()
    {
        // Arrange: POST /payouts answers the batch as data.payoutId, not data.id (sandbox, 21-dic-2026).
        handler.Status = HttpStatusCode.Created;
        handler.Answer = """{"data":{"payoutId":"6e1f-batch","transactions":1,"success":1,"failed":0}}""";

        // Act
        var creation = await Client().CreatePayoutAsync(PayoutsCredentials(), PayoutRequest(), "key-1", CancellationToken.None);

        // Assert
        Assert.Equal(("6e1f-batch", false), (creation.BatchId, creation.Duplicated));
    }

    [Fact]
    public async Task CreatePayoutAsync_RepeatedIdempotencyKey_IsDuplicatedAndNotRefused()
    {
        // Arrange
        handler.Status = HttpStatusCode.Conflict;
        handler.Answer = """{"code":"EXC_022","message":"Idempotency key already used"}""";

        // Act
        var creation = await Client().CreatePayoutAsync(PayoutsCredentials(), PayoutRequest(), "key-1", CancellationToken.None);

        // Assert
        Assert.Equal(((string?)null, true, (string?)null), (creation.BatchId, creation.Duplicated, creation.RejectionReason));
    }

    [Fact]
    public async Task CreatePayoutAsync_BusinessError_IsARefusalWithWompiReason()
    {
        // Arrange
        handler.Status = HttpStatusCode.BadRequest;
        handler.Answer = """{"code":"EXC_010","message":"Saldo insuficiente"}""";

        // Act
        var creation = await Client().CreatePayoutAsync(PayoutsCredentials(), PayoutRequest(), "key-1", CancellationToken.None);

        // Assert
        Assert.Equal(((string?)null, "EXC_010 Saldo insuficiente"), (creation.BatchId, creation.RejectionReason));
    }

    [Fact]
    public async Task GetPayoutTransactionsAsync_FailureReasonAsObject_KeepsWompiMessageAsItIs()
    {
        // Arrange: production answers the reason as an object, not as the string of the OpenAPI (24-dic-2026).
        handler.Answer = """{"data":{"pages":1,"records":[{"id":"trx-1","amountInCents":20833,"status":"FAILED","fee":null,"reference":"ref-1","failureReason":{"code":"C01","message":"El número de identificación no coincide con el de la cuenta indicada"}}]}}""";

        // Act
        var transaction = Assert.Single(await Client().GetPayoutTransactionsAsync(PayoutsCredentials(), "batch-1", CancellationToken.None));

        // Assert
        Assert.Equal(("FAILED", "C01", "El número de identificación no coincide con el de la cuenta indicada"), (transaction.Status, transaction.FailureReason?.Code, transaction.FailureReason?.Text));
    }

    [Theory]
    [InlineData("""{"code":"MOL-5021","description":"El monto es menor al mínimo"}""", "El monto es menor al mínimo")]
    [InlineData("""{"code":"R04"}""", "R04")]
    [InlineData("""{"other":"x"}""", """{"other":"x"}""")]
    [InlineData("\"Cuenta inactiva\"", "Cuenta inactiva")]
    [InlineData("null", null)]
    [InlineData("[\"R1\"]", "[\"R1\"]")]
    public async Task GetPayoutTransactionsAsync_FailureReasonInAnyShape_IsReadWithoutFailing(string failureReason, string? expected)
    {
        // Arrange
        handler.Answer = $$$"""{"data":{"pages":1,"records":[{"id":"trx-1","amountInCents":100,"status":"FAILED","failureReason":{{{failureReason}}}}]}}""";

        // Act
        var transaction = Assert.Single(await Client().GetPayoutTransactionsAsync(PayoutsCredentials(), "batch-1", CancellationToken.None));

        // Assert
        Assert.Equal(expected, transaction.FailureReason?.Text);
    }

    [Fact]
    public async Task GetPayoutLimitsAsync_Answer_ReadsWhatIsLeftToday()
    {
        // Arrange
        handler.Answer = """{"data":{"numberOfTransactionsConsumed":1,"limits":{"dailyLimit":1500000000,"dailyAvailable":1499800000,"dailyConsumed":200000}}}""";

        // Act
        var limits = await Client().GetPayoutLimitsAsync(PayoutsCredentials(), CancellationToken.None);

        // Assert
        Assert.Equal((1_499_800_000L, PayoutsSandboxRoot + "limits"), (limits!.Limits!.DailyAvailable, handler.Requests.Single().ToString()));
    }

    private static MerchantCredentials PayoutsCredentials() => WompiCredentials.Of(MerchantAccountEnvironment.Sandbox, WompiCredentials.Values("pub_x", "prv_x", "events", "integrity", "principal", "api-key"), "WOMPI_ACCOUNT");

    private static Infrastructure.Services.Wompi.Models.WompiPayoutRequest PayoutRequest() => new() { Reference = "ref-1", AccountId = "WOMPI_ACCOUNT", PaymentType = "PROVIDERS" };

    private WompiClient Client()
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(WompiClient.HttpClientName)).Returns(() => new HttpClient(handler, disposeHandler: false));

        var options = Options.Create(new WompiOptions
        {
            SandboxUrl = new Uri(SandboxRoot),
            ProductionUrl = new Uri(ProductionRoot),
            PayoutsSandboxUrl = new Uri(PayoutsSandboxRoot),
            PayoutsProductionUrl = new Uri(PayoutsProductionRoot),
            CheckoutUrl = new Uri("https://checkout.example.com/p/")
        });

        return new WompiClient(factory.Object, options, Mock.Of<ILogger<WompiClient>>());
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        public string Answer { get; set; } = "{}";

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);

            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Answer, System.Text.Encoding.UTF8, "application/json") });
        }
    }
}
