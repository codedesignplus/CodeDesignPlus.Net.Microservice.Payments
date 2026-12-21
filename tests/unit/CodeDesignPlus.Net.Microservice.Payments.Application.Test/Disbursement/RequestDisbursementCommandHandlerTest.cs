using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Disbursement;

/// <summary>
/// El desembolso que otro servicio pide por gRPC (Kappali pendings/802): uno por referencia, con la comisión de la regla
/// activa de la copropiedad, y el rechazo como respuesta en vez de un aviso en el log.
/// </summary>
public class RequestDisbursementCommandHandlerTest
{
    private readonly Mock<IBeneficiaryRepository> beneficiaries = new();
    private readonly Mock<IDisbursementRuleRepository> rules = new();
    private readonly Mock<IDisbursementRepository> disbursements = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly Guid beneficiaryUserId = Guid.NewGuid();
    private readonly Guid beneficiaryId = Guid.NewGuid();

    public RequestDisbursementCommandHandlerTest()
    {
        beneficiaries.Setup(x => x.GetByUserIdAsync(beneficiaryUserId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(Beneficiary());
        disbursements.Setup(x => x.CreateIfAbsentAsync(It.IsAny<DisbursementAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    /// <summary>
    /// Con una regla de 2 %, de un millón la plataforma se queda veinte mil y al beneficiario le quedan novecientos ochenta.
    /// Es la misma cuenta que hacía el consumidor del evento.
    /// </summary>
    [Fact]
    public async Task Handle_BeneficiaryAndPercentageRule_CreatesTheDisbursementWithTheRuleCommission()
    {
        // Arrange
        rules.Setup(x => x.GetActiveByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(DisbursementRuleAggregate.Create(Guid.NewGuid(), CommissionType.Percentage, null, null, 200, null, TestData.Tenant));

        // Act
        var result = await Handler().Handle(Command(1_000_000_00), CancellationToken.None);

        // Assert
        Assert.Equal((DisbursementRejection.None, 20_000_00L, 980_000_00L, false), (result.Rejection, result.Commission, result.DisbursedAmount, result.AlreadyExisted));
    }

    /// <summary>
    /// El desembolso nace con la referencia como id y como pago, para el beneficiario del usuario, y se publica su evento.
    /// </summary>
    [Fact]
    public async Task Handle_NewReference_SavesItUnderTheReferenceAndPublishesIt()
    {
        // Arrange
        var command = Command(500_000_00);
        DisbursementAggregate? saved = null;
        disbursements.Setup(x => x.CreateIfAbsentAsync(It.IsAny<DisbursementAggregate>(), It.IsAny<CancellationToken>())).Callback<DisbursementAggregate, CancellationToken>((d, _) => saved = d).ReturnsAsync(true);

        // Act
        await Handler().Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal((command.ReferenceId, command.ReferenceId, beneficiaryId, 0L, 500_000_00L), (saved!.Id, saved.PaymentId, saved.BeneficiaryId, saved.CommissionAmount, saved.DisbursedAmount));
        pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Sin beneficiario no se crea nada y se responde por qué, en vez de descartarlo con un aviso en el log.
    /// </summary>
    [Fact]
    public async Task Handle_UserWithoutBeneficiary_IsRejectedWithoutCreating()
    {
        // Arrange
        beneficiaries.Setup(x => x.GetByUserIdAsync(beneficiaryUserId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((BeneficiaryAggregate?)null);

        // Act
        var result = await Handler().Handle(Command(1_000_000_00), CancellationToken.None);

        // Assert
        Assert.Equal((DisbursementRejection.NoBeneficiary, AppErrors.BeneficiaryIsNotRegistered.Code), (result.Rejection, result.Error?.Code));
        disbursements.Verify(x => x.CreateIfAbsentAsync(It.IsAny<DisbursementAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Pedirlo otra vez con la misma referencia devuelve el que ya existe: un reintento no reparte dos veces.
    /// </summary>
    [Fact]
    public async Task Handle_RepeatedReference_AnswersTheExistingOneWithoutCreating()
    {
        // Arrange
        var command = Command(1_000_000_00);
        var existing = DisbursementAggregate.Create(command.ReferenceId, command.ReferenceId, beneficiaryId, beneficiaryUserId, 1_000_000_00, 10_000_00, 990_000_00, "COP", TestData.Tenant);
        disbursements.Setup(x => x.FindAsync<DisbursementAggregate>(command.ReferenceId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        // Act
        var result = await Handler().Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal((true, 10_000_00L), (result.AlreadyExisted, result.Commission));
        disbursements.Verify(x => x.CreateIfAbsentAsync(It.IsAny<DisbursementAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Una comisión fija que se lleva todo el valor no deja nada que desembolsar: se rechaza como pedido inválido.
    /// </summary>
    [Fact]
    public async Task Handle_FixedCommissionTakesTheWholeAmount_IsRejectedAsInvalid()
    {
        // Arrange
        rules.Setup(x => x.GetActiveByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(DisbursementRuleAggregate.Create(Guid.NewGuid(), CommissionType.Fixed, 50_000_00, "COP", null, null, TestData.Tenant));

        // Act
        var result = await Handler().Handle(Command(50_000_00), CancellationToken.None);

        // Assert
        Assert.Equal((DisbursementRejection.InvalidRequest, AppErrors.CommissionTakesTheWholeAmount.Code), (result.Rejection, result.Error?.Code));
    }

    private RequestDisbursementCommandHandler Handler() => new(beneficiaries.Object, rules.Object, disbursements.Object, pubsub.Object, Mock.Of<ILogger<RequestDisbursementCommandHandler>>());

    private RequestDisbursementCommand Command(long amount) => new(TestData.Tenant, Guid.NewGuid(), beneficiaryUserId, Money.FromLong(amount, "COP"));

    private BeneficiaryAggregate Beneficiary() => BeneficiaryAggregate.Create(beneficiaryId, beneficiaryUserId, "1007", "Bancolombia", AccountType.Savings, "123456789", "CC", "1020304050", "Ana Restrepo", "CO", "COP", null, null, null, TestData.Tenant);
}
