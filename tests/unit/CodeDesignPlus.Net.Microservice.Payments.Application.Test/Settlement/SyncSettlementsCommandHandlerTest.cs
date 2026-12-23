using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Settlement;

/// <summary>
/// The settlement run announces each paid settlement once, with only the tenant's own payments (Kappali pendings/755).
/// </summary>
/// <remarks>
/// The case is the real one of 14-dec-2026: settlement 3942470 of Wompi paid out on 11-dec the $10.000 PSE of 29-oct, with
/// $965 of commission and $183,35 of its tax: $8.851,65 to the savings account ending in 6062.
/// </remarks>
public class SyncSettlementsCommandHandlerTest
{
    private static readonly Instant CreatedAt = Instant.FromUtc(2026, 10, 30, 13, 59);
    private static readonly Instant PaidAt = Instant.FromUtc(2026, 12, 11, 17, 49);

    private readonly Mock<IMerchantAccountRepository> accounts = new();
    private readonly Mock<IPaymentRepository> payments = new();
    private readonly Mock<ISettlementRepository> settlements = new();
    private readonly Mock<IMerchantCredentialsResolver> credentials = new();
    private readonly Mock<IPaymentProviderFactory> providers = new();
    private readonly Mock<ISettlementProvider> provider = new();
    private readonly Mock<IPubSub> pubsub = new();

    private readonly List<IDomainEvent> published = [];
    private readonly PaymentAggregate own = TestData.Payment();

    public SyncSettlementsCommandHandlerTest()
    {
        var account = TestData.ActiveAccount();

        accounts.Setup(x => x.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync([account]);
        credentials.Setup(x => x.ForAccountAsync(account, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Credentials());
        providers.Setup(x => x.FindSettlements("Wompi")).Returns(provider.Object);
        provider.Setup(x => x.Code).Returns("Wompi");
        settlements.Setup(x => x.CreateIfAbsentAsync(It.IsAny<SettlementAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        pubsub
            .Setup(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<IDomainEvent>, CancellationToken>((events, _) => published.AddRange(events))
            .Returns(Task.CompletedTask);

        provider
            .Setup(x => x.GetBreakdownAsync(It.IsAny<MerchantCredentials>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProviderTransactionBreakdown(Cop(1_000_000L), Cop(96_500L), Cop(18_335L), Cop(885_165L)));
    }

    /// <summary>
    /// A paid settlement is announced with its date, its whole transfer, the receiving account and the tenant's payment.
    /// </summary>
    [Fact]
    public async Task Handle_PaidSettlement_AnnouncesItWithTheTenantsPayment()
    {
        // Arrange
        Settlements(Paid());
        Content(("1584063-1793277348-41424", own.Id.ToString()));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([own]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        var announced = Assert.IsType<SettlementPaidOutDomainEvent>(Assert.Single(published));
        var payment = Assert.Single(announced.Payments);

        Assert.Equal(
            (TestData.Tenant, "Wompi", "3942470", PaidAt, 885_165L, "SAVINGS", "6062", own.Id, 885_165L, 96_500L, 18_335L),
            (announced.Tenant, announced.Provider, announced.ProviderSettlementId, announced.PaidAt, announced.Amount.Amount, announced.BankAccountType, announced.BankAccountLast4, payment.PaymentId, payment.NetAmount.Amount, payment.Fee.Amount, payment.FeeTax.Amount));
    }

    /// <summary>
    /// The merchant may collect outside this service or sell the platform's licenses with the same keys: those transactions
    /// are not the tenant's books and stay out, without asking the provider for their breakdown.
    /// </summary>
    [Fact]
    public async Task Handle_SettlementWithForeignTransactions_KeepsOnlyTheTenantsPayments()
    {
        // Arrange
        var license = TestData.Payment(platformAccount: true);

        Settlements(Paid());
        Content(("tx-own", own.Id.ToString()), ("tx-link", "VPOS_ZBYhsP_1793277299974"), ("tx-license", license.Id.ToString()));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([own, license]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        var announced = Assert.IsType<SettlementPaidOutDomainEvent>(Assert.Single(published));

        Assert.Equal(["tx-own"], announced.Payments.Select(x => x.ProviderTransactionId));
        provider.Verify(x => x.GetBreakdownAsync(It.IsAny<MerchantCredentials>(), "tx-license", It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// With the payouts paid out of the gateway's wallet, a settlement only moved the collected money into that wallet: it is
    /// recorded as such and not announced as a transfer to the bank. The case of 22-dec-2026 in Conjunto Prueba Giros: settlement
    /// 4245594 of $8.851,65 named the account ending in 6062 while the money stayed in the Wompi Cuenta (pendings/660, B3.0).
    /// </summary>
    [Fact]
    public async Task Handle_PayoutsFromGatewayWallet_RecordsTheSettlementWithoutAnnouncingIt()
    {
        // Arrange
        var wallet = TestData.ActiveAccount("WOMPI_ACCOUNT");
        SettlementAggregate? recorded = null;

        accounts.Setup(x => x.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync([wallet]);
        credentials.Setup(x => x.ForAccountAsync(wallet, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Credentials());
        settlements
            .Setup(x => x.CreateIfAbsentAsync(It.IsAny<SettlementAggregate>(), It.IsAny<CancellationToken>()))
            .Callback<SettlementAggregate, CancellationToken>((settlement, _) => recorded = settlement)
            .ReturnsAsync(true);
        Settlements(new ProviderSettlement("4245594", true, CreatedAt, PaidAt, "SAVINGS", "6062"));
        Content(("1584063-1793277348-41424", own.Id.ToString()));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([own]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        Assert.Equal((SettlementDestination.GatewayWallet, 0), (recorded?.Destination, published.Count));
    }

    /// <summary>
    /// With the payouts paid out of a bank account registered at the gateway, the collected money is not in a wallet of the
    /// gateway: the settlement went to the bank and is announced.
    /// </summary>
    [Fact]
    public async Task Handle_PayoutsFromBankAccount_AnnouncesTheSettlement()
    {
        // Arrange
        var bank = TestData.ActiveAccount("bank-account-1");

        accounts.Setup(x => x.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync([bank]);
        credentials.Setup(x => x.ForAccountAsync(bank, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Credentials());
        Settlements(Paid());
        Content(("1584063-1793277348-41424", own.Id.ToString()));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([own]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        Assert.IsType<SettlementPaidOutDomainEvent>(Assert.Single(published));
    }

    /// <summary>
    /// A settlement still in process is not recorded: the next run looks at it again.
    /// </summary>
    [Fact]
    public async Task Handle_SettlementNotPaid_IsNotRecorded()
    {
        // Arrange
        Settlements(Paid() with { IsPaid = false });

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        settlements.Verify(x => x.CreateIfAbsentAsync(It.IsAny<SettlementAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// A settlement already recorded is not read nor announced again.
    /// </summary>
    [Fact]
    public async Task Handle_SettlementAlreadyRecorded_IsNotAnnouncedAgain()
    {
        // Arrange
        Settlements(Paid());
        settlements.Setup(x => x.ExistsAsync(SettlementAggregate.IdFor(TestData.Tenant, "Wompi", "3942470"), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        provider.Verify(x => x.GetContentAsync(It.IsAny<MerchantCredentials>(), It.IsAny<ProviderSettlement>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// A settlement that carried none of the tenant's payments is not recorded nor announced.
    /// </summary>
    [Fact]
    public async Task Handle_SettlementWithoutTenantPayments_IsNotAnnounced()
    {
        // Arrange
        Settlements(Paid());
        Content(("tx-link", "VPOS_ZBYhsP_1793277299974"));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None);

        // Assert
        Assert.Empty(published);
    }

    /// <summary>
    /// An account whose provider fails does not hide it: the run throws at the end so the job panel shows it (rule 23).
    /// </summary>
    [Fact]
    public async Task Handle_ProviderFails_ThrowsAtTheEnd()
    {
        // Arrange
        provider
            .Setup(x => x.GetSettlementsAsync(It.IsAny<MerchantCredentials>(), It.IsAny<Instant>(), It.IsAny<Instant>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));

        // Act
        var exception = await Record.ExceptionAsync(() => Handler().Handle(new SyncSettlementsCommand(), CancellationToken.None).AsTask());

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    /// <summary>
    /// Asked for one tenant, only its account is read: the quote of its payout does not walk every merchant (Kappali pendings/660).
    /// </summary>
    [Fact]
    public async Task Handle_OneTenant_ReadsOnlyItsAccount()
    {
        // Arrange
        var account = TestData.ActiveAccount();

        accounts.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(account);
        credentials.Setup(x => x.ForAccountAsync(account, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Credentials());
        Settlements(Paid());
        Content(("1584063-1793277348-41424", own.Id.ToString()));
        payments.Setup(x => x.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([own]);

        // Act
        await Handler().Handle(new SyncSettlementsCommand(TestData.Tenant), CancellationToken.None);

        // Assert
        accounts.Verify(x => x.GetActiveAsync(It.IsAny<CancellationToken>()), Times.Never);
        Assert.Single(published);
    }

    private SyncSettlementsCommandHandler Handler() => new(accounts.Object, payments.Object, settlements.Object, credentials.Object, providers.Object, pubsub.Object, Options.Create(new PaymentProvidersOptions()), NullLogger<SyncSettlementsCommandHandler>.Instance);

    private static ProviderSettlement Paid() => new("3942470", true, CreatedAt, PaidAt, "SAVINGS", "6062");

    private void Settlements(params ProviderSettlement[] list) => provider
        .Setup(x => x.GetSettlementsAsync(It.IsAny<MerchantCredentials>(), It.IsAny<Instant>(), It.IsAny<Instant>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(list);

    private void Content(params (string TransactionId, string Reference)[] transactions) => provider
        .Setup(x => x.GetContentAsync(It.IsAny<MerchantCredentials>(), It.IsAny<ProviderSettlement>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ProviderSettlementContent(Cop(885_165L), [.. transactions.Select(x => new ProviderSettledTransaction(x.TransactionId, x.Reference))]));

    private static Money Cop(long amount) => Money.FromLong(amount, "COP");
}
