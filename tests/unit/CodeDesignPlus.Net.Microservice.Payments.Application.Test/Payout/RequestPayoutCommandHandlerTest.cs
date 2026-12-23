using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.RequestPayout;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.GetPayout;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Payout;

/// <summary>
/// A payout request is quoted first, registered once per id and sent to the gateway; what the gateway cannot pay now is
/// answered as a rejection and creates nothing (pendings/660, B2.2).
/// </summary>
public class RequestPayoutCommandHandlerTest
{
    private readonly Mock<IPayoutRepository> repository = new();
    private readonly Mock<IPayoutConnections> connections = new();
    private readonly Mock<IBeneficiaryRepository> beneficiaries = new();
    private readonly Mock<IPayoutQuoter> quoter = new();
    private readonly Mock<IPayoutSubmitter> submitter = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly Guid beneficiaryId = Guid.NewGuid();
    private readonly PayoutConnection connection;

    public RequestPayoutCommandHandlerTest()
    {
        var gateway = new Mock<IPayoutProvider>();
        gateway.SetupGet(x => x.Code).Returns("Wompi");

        connection = new PayoutConnection(TestData.ActiveAccount("WOMPI_ACCOUNT"), TestData.Credentials() with { PayoutsSourceAccountId = "WOMPI_ACCOUNT" }, gateway.Object);

        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(connection);
        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(Beneficiary());
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<PayoutAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        quoter.Setup(x => x.QuoteAsync(connection, It.IsAny<Money>(), It.IsAny<BeneficiaryAggregate?>(), It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection _, Money amount, BeneficiaryAggregate? _, CancellationToken _) => Quote(amount, PayoutRejection.None, null));
        submitter.Setup(x => x.SubmitAsync(It.IsAny<PayoutAggregate>(), connection, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutAggregate payout, PayoutConnection _, CancellationToken _) => payout);
    }

    [Fact]
    public async Task Handle_GatewayCanPayIt_RegistersAndSendsIt()
    {
        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.None, PayoutStatus.Requested), (result.Rejection, result.Payout!.Status));
        submitter.Verify(x => x.SubmitAsync(It.IsAny<PayoutAggregate>(), connection, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_SourceAccountShort_RejectsWithoutCreatingAnything()
    {
        // Arrange
        quoter.Setup(x => x.QuoteAsync(connection, It.IsAny<Money>(), It.IsAny<BeneficiaryAggregate?>(), It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection _, Money amount, BeneficiaryAggregate? _, CancellationToken _) => Quote(amount, PayoutRejection.InsufficientGatewayBalance, AppErrors.PayoutGatewayBalanceIsInsufficient));

        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.InsufficientGatewayBalance, AppErrors.PayoutGatewayBalanceIsInsufficient.Code, (object?)null), (result.Rejection, result.Error?.Code, (object?)result.Payout));
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<PayoutAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        submitter.Verify(x => x.SubmitAsync(It.IsAny<PayoutAggregate>(), It.IsAny<PayoutConnection>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_AccountWithoutPayouts_RejectsAsNotConnected()
    {
        // Arrange
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection?)null);

        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.PayoutsNotConnected, AppErrors.PayoutsAreNotEnabled.Code), (result.Rejection, result.Error?.Code));
    }

    [Fact]
    public async Task Handle_BeneficiaryOfAnotherTenant_RejectsAsNotFound()
    {
        // Arrange
        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(BeneficiaryAggregate.Create(beneficiaryId, Guid.NewGuid(), null, TestData.BankAccount("NIT", "900123456", "Aseo SAS")));

        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal(PayoutRejection.BeneficiaryNotFound, result.Rejection);
    }

    /// <summary>
    /// The balance is sent without approval, so a withdrawal reaches only an own account of the organization: one of a third
    /// party is rejected and nothing is created (pendings/660, B3.1).
    /// </summary>
    [Fact]
    public async Task Handle_WithdrawalToAThirdParty_RejectsWithoutCreatingAnything()
    {
        // Act
        var result = await Handler().Handle(Command() with { Purpose = PayoutPurpose.Withdrawal }, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.InvalidRequest, AppErrors.WithdrawalBeneficiaryIsNotOwnAccount.Code), (result.Rejection, result.Error?.Code));
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<PayoutAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// A withdrawal to an own account of the organization is registered and sent like any payout.
    /// </summary>
    [Fact]
    public async Task Handle_WithdrawalToAnOwnAccount_RegistersAndSendsIt()
    {
        // Arrange
        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(BeneficiaryAggregate.Create(beneficiaryId, TestData.Tenant, null, TestData.BankAccount("NIT", "901234567", "Conjunto Prueba Giros"), isOwnAccount: true));

        // Act
        var result = await Handler().Handle(Command() with { Purpose = PayoutPurpose.Withdrawal }, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.None, PayoutPurpose.Withdrawal), (result.Rejection, result.Payout!.Purpose));
    }

    [Fact]
    public async Task Handle_RepeatedIdOfASentPayout_AnswersItWithoutCreatingNorSendingAgain()
    {
        // Arrange
        var command = Command();
        var registered = PayoutAggregate.Request(command.Id, command.Tenant, command.Module, command.ReferenceId, command.Purpose, command.BeneficiaryId, command.Amount, command.Description, command.RequestedBy);
        registered.MarkSubmitted("Wompi", "batch-1");
        repository.Setup(x => x.FindAsync<PayoutAggregate>(command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(registered);

        // Act
        var result = await Handler().Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal(command.Id, result.Payout!.Id);
        repository.Verify(x => x.CreateIfAbsentAsync(It.IsAny<PayoutAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        submitter.Verify(x => x.SubmitAsync(It.IsAny<PayoutAggregate>(), It.IsAny<PayoutConnection>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_RepeatedIdOfAPayoutLeftUnsent_SendsIt()
    {
        // Arrange
        var command = Command();
        var registered = PayoutAggregate.Request(command.Id, command.Tenant, command.Module, command.ReferenceId, command.Purpose, command.BeneficiaryId, command.Amount, command.Description, command.RequestedBy);
        repository.Setup(x => x.FindAsync<PayoutAggregate>(command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(registered);

        // Act
        await Handler().Handle(command, CancellationToken.None);

        // Assert
        submitter.Verify(x => x.SubmitAsync(registered, connection, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPayout_OfAnotherTenant_IsNotFound()
    {
        // Arrange
        var command = Command();
        var registered = PayoutAggregate.Request(command.Id, command.Tenant, command.Module, command.ReferenceId, command.Purpose, command.BeneficiaryId, command.Amount, command.Description, command.RequestedBy);
        repository.Setup(x => x.FindAsync<PayoutAggregate>(command.Id, It.IsAny<CancellationToken>())).ReturnsAsync(registered);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await new GetPayoutQueryHandler(repository.Object).Handle(new GetPayoutQuery(command.Id, Guid.NewGuid()), CancellationToken.None));

        // Assert
        Assert.Equal(AppErrors.PayoutNotFound.GetCode(), exception.Code);
    }

    private static PayoutQuote Quote(Money amount, PayoutRejection rejection, Error? error) => new("Wompi", amount, Money.FromLong(0, amount.Currency), Money.FromLong(0, amount.Currency), Money.FromLong(0, amount.Currency), amount, null, null, rejection, error);

    private RequestPayoutCommandHandler Handler() => new(repository.Object, connections.Object, beneficiaries.Object, quoter.Object, submitter.Object, pubsub.Object, Mock.Of<ILogger<RequestPayoutCommandHandler>>());

    private RequestPayoutCommand Command() => new(Guid.NewGuid(), TestData.Tenant, "Expenses", Guid.NewGuid(), PayoutPurpose.Expense, beneficiaryId, Money.FromLong(50_000_000L, "COP"), "Pago de aseo de octubre", TestData.User);

    private BeneficiaryAggregate Beneficiary() => BeneficiaryAggregate.Create(beneficiaryId, TestData.Tenant, null, TestData.BankAccount("NIT", "900123456", "Aseo SAS"));
}
