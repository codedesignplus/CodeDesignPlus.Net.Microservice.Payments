using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Extensions;
using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.gRpc.Clients.Services.Currencies;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Services.Wompi;

/// <summary>
/// The settlements Wompi paid out of a merchant's account, read from its undocumented <c>/disbursements</c> and the
/// <c>entries</c> of each transaction (Kappali pendings/755).
/// </summary>
/// <remarks>
/// The bodies are the real ones seen in production on 14-dec-2026 (<c>tools/wompi/prod-observations/20261214-113210.json</c>),
/// with the personal data left out.
/// </remarks>
public class WompiSettlementTest
{
    private const string Disbursements = """
        {
          "data": [
            {
              "id": 3942470,
              "merchant_id": 584063,
              "amount_in_cents": 885165,
              "status": "APPROVED",
              "bank_account_type": "SAVINGS",
              "bank_account_number": "68900006062",
              "created_at": "2026-10-30T13:59:22.533Z",
              "updated_at": "2026-12-11T17:49:07.354Z"
            }
          ],
          "meta": { "page": 1, "page_size": 50, "total_results": 1 }
        }
        """;

    private const string Transaction = """
        {
          "data": {
            "id": "1584063-1793277348-41424",
            "amount_in_cents": 1000000,
            "reference": "VPOS_ZBYhsP_1793277299974_kgeo2jnx51f",
            "currency": "COP",
            "status": "APPROVED",
            "entries": [
              { "amount_in_cents": 1000000, "concept": "PAYMENT" },
              { "amount_in_cents": -96500, "concept": "TRANSACTION_FEE" },
              { "amount_in_cents": -18335, "concept": "TRANSACTION_FEE_VAT" }
            ],
            "disbursement": { "id": 3942470, "amount_in_cents": 885165, "status": "APPROVED", "created_at": "2026-10-30T13:59:22.533Z", "updated_at": "2026-12-11T17:49:07.354Z" }
          }
        }
        """;

    private readonly Mock<IWompiClient> client = new();
    private readonly Mock<ICurrencyGrpc> currencies = new();

    private readonly MerchantCredentials credentials = new("Wompi", MerchantAccountEnvironment.Production, "pub_prod_tenant", new MerchantSecrets("prv_prod_tenant", "events", "integrity", null, null), null);

    public WompiSettlementTest()
    {
        currencies.Setup(x => x.GetCurrencyAsync(It.IsAny<GetCurrencyRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", 2, 170));
    }

    /// <summary>
    /// The approved settlement is paid, on the day it was approved, and only the last four digits of the account leave the adapter.
    /// </summary>
    [Fact]
    public async Task GetSettlementsAsync_ApprovedDisbursement_IsPaidOnItsUpdateWithTheLastFourDigits()
    {
        // Arrange
        client.Setup(x => x.GetDisbursementsAsync("prv_prod_tenant", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(JsonSerializer.Deserialize<WompiPage<WompiDisbursement>>(Disbursements)!.Data!);

        // Act
        var settlement = Assert.Single(await Provider().GetSettlementsAsync(credentials, Instant.FromUtc(2026, 9, 15, 0, 0), Instant.FromUtc(2026, 12, 15, 0, 0), CancellationToken.None));

        // Assert
        Assert.Equal(
            ("3942470", true, Instant.FromUtc(2026, 12, 11, 17, 49, 7).PlusNanoseconds(354_000_000), "SAVINGS", "6062"),
            (settlement.Id, settlement.IsPaid, settlement.PaidAt, settlement.BankAccountType, settlement.BankAccountLast4));
    }

    /// <summary>
    /// A settlement Wompi has not approved yet is not paid.
    /// </summary>
    [Fact]
    public async Task GetSettlementsAsync_PendingDisbursement_IsNotPaid()
    {
        // Arrange
        client.Setup(x => x.GetDisbursementsAsync(It.IsAny<string>(), It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WompiDisbursement { Id = 1, AmountInCents = 100, Status = "PENDING", CreatedAt = "2026-12-14T10:00:00Z", UpdatedAt = "2026-12-14T10:00:00Z" }]);

        // Act
        var settlement = Assert.Single(await Provider().GetSettlementsAsync(credentials, Instant.FromUtc(2026, 9, 15, 0, 0), Instant.FromUtc(2026, 12, 15, 0, 0), CancellationToken.None));

        // Assert
        Assert.False(settlement.IsPaid);
    }

    /// <summary>
    /// The content keeps only the transactions that went out in that settlement, and the transfer in their currency.
    /// </summary>
    [Fact]
    public async Task GetContentAsync_TransactionsOfSeveralSettlements_KeepsTheOnesOfThisSettlement()
    {
        // Arrange
        client.Setup(x => x.GetTransactionsAsync("prv_prod_tenant", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new WompiTransaction { Id = "tx-1", Reference = "ref-1", Currency = "COP", Disbursement = new WompiTransactionDisbursement { Id = 3942470, AmountInCents = 885_165 } },
                new WompiTransaction { Id = "tx-2", Reference = "ref-2", Currency = "COP", Disbursement = new WompiTransactionDisbursement { Id = 1, AmountInCents = 10 } },
                new WompiTransaction { Id = "tx-3", Reference = "ref-3", Currency = "COP" }
            ]);

        // Act
        var content = await Provider().GetContentAsync(credentials, Settlement(), CancellationToken.None);

        // Assert
        Assert.Equal((885_165L, "COP", "tx-1"), (content!.Amount.Amount, content.Amount.Currency, Assert.Single(content.Transactions).TransactionId));
    }

    /// <summary>
    /// The breakdown comes from the entries: gross, commission and its tax positive, and the net they add up to.
    /// </summary>
    [Fact]
    public async Task GetBreakdownAsync_RealPse_GivesGrossFeeTaxAndNet()
    {
        // Arrange
        client.Setup(x => x.GetTransactionAsync("prv_prod_tenant", "1584063-1793277348-41424", It.IsAny<CancellationToken>()))
            .ReturnsAsync(JsonSerializer.Deserialize<WompiResponse<WompiTransaction>>(Transaction)!.Data!);

        // Act
        var breakdown = await Provider().GetBreakdownAsync(credentials, "1584063-1793277348-41424", CancellationToken.None);

        // Assert
        Assert.Equal((1_000_000L, 96_500L, 18_335L, 885_165L), (breakdown.Gross.Amount, breakdown.Fee.Amount, breakdown.FeeTax.Amount, breakdown.Net.Amount));
    }

    /// <summary>
    /// Without entries the breakdown is not guessed.
    /// </summary>
    [Fact]
    public async Task GetBreakdownAsync_WithoutEntries_Throws()
    {
        // Arrange
        client.Setup(x => x.GetTransactionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WompiTransaction { Id = "tx-1", Currency = "COP" });

        // Act
        var exception = await Record.ExceptionAsync(() => Provider().GetBreakdownAsync(credentials, "tx-1", CancellationToken.None));

        // Assert
        Assert.Equal(Errors.SettlementBreakdownIsMissing.GetCode(), Assert.IsType<CodeDesignPlusException>(exception).Code);
    }

    private static ProviderSettlement Settlement() => new("3942470", true, Instant.FromUtc(2026, 10, 30, 13, 59), Instant.FromUtc(2026, 12, 11, 17, 49), "SAVINGS", "6062");

    private WompiProvider Provider() => new(client.Object, currencies.Object, Options.Create(new WompiOptions()), Mock.Of<ILogger<WompiProvider>>());
}
