using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Payout;

/// <summary>
/// A requested payout is sent once with its id as idempotency key, and its outcome is read from the gateway and published
/// once (pendings/660, B2.3).
/// </summary>
public class PayoutSubmitterTest
{
    private readonly Mock<IPayoutRepository> repository = new();
    private readonly Mock<IBeneficiaryRepository> beneficiaries = new();
    private readonly Mock<IBeneficiaryAccountNumbers> accountNumbers = new();
    private readonly Mock<IGatewayBanks> gatewayBanks = new();
    private readonly Mock<IPayoutProvider> gateway = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly List<IDomainEvent> published = [];
    private readonly PayoutAggregate payout;
    private readonly PayoutConnection connection;

    public PayoutSubmitterTest()
    {
        var beneficiaryId = Guid.NewGuid();

        payout = PayoutAggregate.Request(Guid.NewGuid(), TestData.Tenant, "Expenses", Guid.NewGuid(), PayoutPurpose.Expense, beneficiaryId, Money.FromLong(50_000_000L, "COP"), "Pago de aseo", TestData.User);
        payout.GetAndClearEvents();

        gateway.SetupGet(x => x.Code).Returns("Wompi");
        connection = new PayoutConnection(TestData.ActiveAccount("WOMPI_ACCOUNT"), TestData.Credentials() with { PayoutsSourceAccountId = "WOMPI_ACCOUNT" }, gateway.Object);

        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(BeneficiaryAggregate.Create(beneficiaryId, TestData.Tenant, null, TestData.BankAccount("NIT", "900123456", "Aseo SAS")));
        gatewayBanks.Setup(x => x.FindAsync(It.IsAny<PayoutConnection>(), "1007", It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutBank("fe0dc841-bancolombia", "Bancolombia", "1007"));
        accountNumbers.Setup(x => x.OpenAsync(TestData.Tenant, "vault:v1:number", It.IsAny<CancellationToken>())).ReturnsAsync("123456789");
        repository.Setup(x => x.FindAsync<PayoutAggregate>(payout.Id, It.IsAny<CancellationToken>())).ReturnsAsync(payout);
        repository
            .Setup(x => x.UpdateWithRetryAsync(It.IsAny<Func<Task<PayoutAggregate>>>(), It.IsAny<Func<PayoutAggregate, bool>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<Task<PayoutAggregate>> load, Func<PayoutAggregate, bool> mutate, CancellationToken _) => mutate(await load()));
        pubsub.Setup(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>())).Callback<IReadOnlyList<IDomainEvent>, CancellationToken>((events, _) => published.AddRange(events)).Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task SubmitAsync_PaidAtOnce_PublishesTheCompletionWithTheChargesReported()
    {
        // Arrange
        gateway.Setup(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), connection.Credentials, It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutSubmission("batch-1", null));
        gateway.Setup(x => x.GetPayoutStateAsync(connection.Credentials, "batch-1", "COP", It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderPayoutState(PayoutStatus.Completed, "trx-1", Charges(), Instant.FromUtc(2026, 12, 22, 15, 0), null));

        // Act
        var sent = await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        var completed = Assert.Single(published.OfType<PayoutCompletedDomainEvent>());
        Assert.Equal((PayoutStatus.Completed, "batch-1", 663_863L), (sent.Status, sent.ProviderBatchId, completed.Charges!.ChargesAmount()));
    }

    [Fact]
    public async Task SubmitAsync_SendsThePayoutIdAsIdempotencyKeyAndTheOpenedNumber()
    {
        // Arrange
        PayoutOrder? order = null;
        gateway.Setup(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), connection.Credentials, It.IsAny<CancellationToken>())).Callback<PayoutOrder, MerchantCredentials, CancellationToken>((x, _, _) => order = x).ReturnsAsync(new PayoutSubmission("batch-1", null));
        gateway.Setup(x => x.GetPayoutStateAsync(connection.Credentials, "batch-1", "COP", It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderPayoutState(PayoutStatus.AwaitingApproval, null, null, null, null));

        // Act
        await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        Assert.Equal((payout.Id, "123456789", true), (order!.PayoutId, order.Beneficiary.AccountNumber, order.Beneficiary.IsLegalEntity));
    }

    [Fact]
    public async Task SubmitAsync_TranslatesTheCatalogCodeToTheGatewayIdOfTheBank()
    {
        // Arrange: the beneficiary stores 1007, the ACH code; Wompi takes its own id (pendings/809).
        PayoutOrder? order = null;
        gateway.Setup(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), connection.Credentials, It.IsAny<CancellationToken>())).Callback<PayoutOrder, MerchantCredentials, CancellationToken>((x, _, _) => order = x).ReturnsAsync(new PayoutSubmission("batch-1", null));
        gateway.Setup(x => x.GetPayoutStateAsync(connection.Credentials, "batch-1", "COP", It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderPayoutState(PayoutStatus.AwaitingApproval, null, null, null, null));

        // Act
        await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        Assert.Equal("fe0dc841-bancolombia", order!.Beneficiary.BankId);
    }

    [Fact]
    public async Task SubmitAsync_GatewayDoesNotPayTheBank_FailsWithoutSendingNorOpeningTheNumber()
    {
        // Arrange
        gatewayBanks.Setup(x => x.FindAsync(It.IsAny<PayoutConnection>(), "1007", It.IsAny<CancellationToken>())).ReturnsAsync((PayoutBank?)null);

        // Act
        var sent = await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        Assert.Equal(PayoutStatus.Failed, sent.Status);
        gateway.Verify(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), It.IsAny<MerchantCredentials>(), It.IsAny<CancellationToken>()), Times.Never);
        accountNumbers.Verify(x => x.OpenAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SubmitAsync_WaitingForAnApprover_StaysOpenWithoutPublishingAnOutcome()
    {
        // Arrange
        gateway.Setup(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), connection.Credentials, It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutSubmission("batch-1", null));
        gateway.Setup(x => x.GetPayoutStateAsync(connection.Credentials, "batch-1", "COP", It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderPayoutState(PayoutStatus.AwaitingApproval, null, null, null, null));

        // Act
        var sent = await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutStatus.AwaitingApproval, 0), (sent.Status, published.Count(x => x is PayoutCompletedDomainEvent or PayoutFailedDomainEvent)));
    }

    [Fact]
    public async Task SubmitAsync_RefusedByTheGateway_PublishesTheFailure()
    {
        // Arrange
        gateway.Setup(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), connection.Credentials, It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutSubmission(null, "EXC_010 Fondos insuficientes"));

        // Act
        var sent = await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        var failed = Assert.Single(published.OfType<PayoutFailedDomainEvent>());
        Assert.Equal((PayoutStatus.Failed, "EXC_010 Fondos insuficientes"), (sent.Status, failed.FailureReason));
    }

    [Fact]
    public async Task SubmitAsync_AlreadySent_DoesNotSendAgain()
    {
        // Arrange
        payout.MarkSubmitted("Wompi", "batch-1");

        // Act
        await Submitter().SubmitAsync(payout, connection, CancellationToken.None);

        // Assert
        gateway.Verify(x => x.SubmitAsync(It.IsAny<PayoutOrder>(), It.IsAny<MerchantCredentials>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RefreshAsync_TheSameOutcomeTwice_PublishesItOnce()
    {
        // Arrange
        payout.MarkSubmitted("Wompi", "batch-1");
        gateway.Setup(x => x.GetPayoutStateAsync(connection.Credentials, "batch-1", "COP", It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderPayoutState(PayoutStatus.Completed, "trx-1", Charges(), Instant.FromUtc(2026, 12, 22, 15, 0), null));

        // Act
        await Submitter().RefreshAsync(payout, connection, CancellationToken.None);
        await Submitter().RefreshAsync(payout, connection, CancellationToken.None);

        // Assert
        Assert.Single(published.OfType<PayoutCompletedDomainEvent>());
    }

    private static PayoutCharges Charges() => new(Money.FromLong(184_900L, "COP"), Money.FromLong(200_000L, "COP"), Money.FromLong(73_131L, "COP"), Money.FromLong(205_832L, "COP"), Money.FromLong(50_663_863L, "COP"));

    private PayoutSubmitter Submitter() => new(repository.Object, beneficiaries.Object, accountNumbers.Object, gatewayBanks.Object, pubsub.Object, Mock.Of<ILogger<PayoutSubmitter>>());
}
