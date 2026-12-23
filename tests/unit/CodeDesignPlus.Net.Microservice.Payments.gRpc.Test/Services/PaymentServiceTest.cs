using System.Reflection;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Commands.InitiatePayment;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.GetPayout;
using CodeDesignPlus.Net.Microservice.Payments.gRpc;
using Microsoft.AspNetCore.Authorization;

namespace CodeDesignPlus.Net.Microservice.Payments.gRpc.Test.Services;

/// <summary>
/// The contract with the modules that charge and pay through this service.
/// </summary>
public class PaymentServiceTest
{
    public PaymentServiceTest()
    {
        CodeDesignPlus.Net.Microservice.Payments.gRpc.Core.Mapster.MapsterConfig.Configure();
    }

    [Theory]
    [InlineData(nameof(PaymentService.GetMerchantAccount))]
    [InlineData(nameof(PaymentService.RequestPayout))]
    [InlineData(nameof(PaymentService.GetPayout))]
    [InlineData(nameof(PaymentService.GetPaymentStatus))]
    [InlineData(nameof(PaymentService.RequestDisbursement))]
    public void WorkerMethods_AreAnonymous(string method)
    {
        // Arrange: a worker calls them without a user token; the tenant travels in the request.
        var info = typeof(PaymentService).GetMethod(method)!;

        // Act
        var anonymous = info.GetCustomAttribute<AllowAnonymousAttribute>();

        // Assert
        Assert.NotNull(anonymous);
    }

    [Fact]
    public void InitiatePayment_StaysAuthenticated()
    {
        // Arrange
        var info = typeof(PaymentService).GetMethod(nameof(PaymentService.InitiatePayment))!;

        // Act
        var anonymous = info.GetCustomAttribute<AllowAnonymousAttribute>();

        // Assert
        Assert.Null(anonymous);
    }

    [Fact]
    public void Adapt_RequestFromAnUpgradedCaller_CarriesProviderReturnUrlAndPlatformAccount()
    {
        // Arrange
        var request = Request();
        request.Provider = "Wompi";
        request.ReturnUrl = "https://www.example.com/return";
        request.PlatformAccount = true;

        // Act
        var command = request.Adapt<InitiatePaymentCommand>();

        // Assert
        Assert.Equal(("Wompi", "https://www.example.com/return", true), (command.Provider, command.ReturnUrl, command.PlatformAccount));
    }

    [Fact]
    public void Adapt_RequestWithoutProvider_LeavesItToTheAccount()
    {
        // Act
        var command = Request().Adapt<InitiatePaymentCommand>();

        // Assert
        Assert.Equal(((string?)null, (string?)null, false), (command.Provider, command.ReturnUrl, command.PlatformAccount));
    }

    [Fact]
    public void Adapt_BuyerWithoutDocument_IsAccepted()
    {
        // Arrange: the hosted page asks the payer for what the caller did not send.
        var request = Request();
        request.Buyer.ClearDocument();
        request.Buyer.TypeDocument = null;

        // Act
        var command = request.Adapt<InitiatePaymentCommand>();

        // Assert
        Assert.Null(command.Buyer.Document);
    }

    /// <summary>
    /// Sin beneficiario, la respuesta lo dice con su motivo y su código, en vez de fallar la llamada: repetirla da lo mismo
    /// hasta que se registre (Kappali pendings/802).
    /// </summary>
    [Fact]
    public async Task RequestDisbursement_WithoutBeneficiary_AnswersTheRejectionWithItsCode()
    {
        // Arrange
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(It.IsAny<RequestDisbursementCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DisbursementRequestResult.Rejected(Application.Disbursement.Commands.RequestDisbursement.DisbursementRejection.NoBeneficiary, Application.Errors.BeneficiaryIsNotRegistered, "COP"));

        var service = new PaymentService(mediator.Object, Mock.Of<IMapper>());

        // Act
        var response = await service.RequestDisbursement(DisbursementRequest(), Context());

        // Assert
        Assert.Equal((gRpc.DisbursementRejection.NoBeneficiary, Application.Errors.BeneficiaryIsNotRegistered.Code, string.Empty), (response.Rejection, response.ErrorCode, response.DisbursementId));
    }

    /// <summary>
    /// El desembolso creado vuelve con su id, la comisión y lo que le queda al beneficiario, en la moneda del pedido.
    /// </summary>
    [Fact]
    public async Task RequestDisbursement_Created_AnswersTheCommissionAndTheDisbursedAmount()
    {
        // Arrange
        var id = Guid.NewGuid();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(It.IsAny<RequestDisbursementCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DisbursementRequestResult(id, 20_000_00, 980_000_00, "COP", false, Application.Disbursement.Commands.RequestDisbursement.DisbursementRejection.None, null));

        var service = new PaymentService(mediator.Object, Mock.Of<IMapper>());

        // Act
        var response = await service.RequestDisbursement(DisbursementRequest(), Context());

        // Assert
        Assert.Equal((id.ToString(), 20_000_00L, 980_000_00L, "COP", gRpc.DisbursementRejection.Unspecified), (response.DisbursementId, response.Commission.Value, response.DisbursedAmount.Value, response.DisbursedAmount.Currency, response.Rejection));
    }

    /// <summary>
    /// Un pedido que no se puede leer se rechaza como inválido sin llegar al comando.
    /// </summary>
    [Fact]
    public async Task RequestDisbursement_UnreadableTenant_IsRejectedAsInvalidWithoutSendingTheCommand()
    {
        // Arrange
        var mediator = new Mock<IMediator>(MockBehavior.Strict);
        var service = new PaymentService(mediator.Object, Mock.Of<IMapper>());
        var request = DisbursementRequest();
        request.Tenant = "not-a-tenant";

        // Act
        var response = await service.RequestDisbursement(request, Context());

        // Assert
        Assert.Equal(gRpc.DisbursementRejection.InvalidRequest, response.Rejection);
    }

    /// <summary>
    /// A finished payout tells when it finished, so whoever missed its event can close it with its real date (Kappali
    /// pendings/660); an open one leaves it empty.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetPayout_TellsWhenItFinished(bool finished)
    {
        // Arrange
        var finishedAt = NodaTime.Instant.FromUtc(2026, 12, 23, 17, 16, 5);
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(x => x.Send(It.IsAny<GetPayoutQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PayoutDto { Id = Guid.NewGuid(), Module = "Accounting", Amount = CodeDesignPlus.Net.ValueObjects.Financial.Money.FromLong(100L, "COP"), FinishedAt = finished ? finishedAt : null });

        var service = new PaymentService(mediator.Object, Mock.Of<IMapper>());

        // Act
        var response = await service.GetPayout(new GetPayoutRequest { Id = Guid.NewGuid().ToString(), Tenant = Guid.NewGuid().ToString() }, Context());

        // Assert
        Assert.Equal(finished ? finishedAt.ToDateTimeOffset() : null, response.FinishedAt?.ToDateTimeOffset());
    }

    private static RequestDisbursementRequest DisbursementRequest() => new()
    {
        Tenant = Guid.NewGuid().ToString(),
        ReferenceId = Guid.NewGuid().ToString(),
        BeneficiaryUserId = Guid.NewGuid().ToString(),
        Amount = new Amount { Value = 1_000_000_00, Currency = "COP" }
    };

    private static ServerCallContext Context() => TestServerCallContext.Create("RequestDisbursement", null, DateTime.UtcNow.AddMinutes(1), [], CancellationToken.None, "127.0.0.1", null, null, _ => Task.CompletedTask, () => new WriteOptions(), _ => { });

    private static InitiatePaymentRequest Request() => new()
    {
        Id = Guid.NewGuid().ToString(),
        Module = "Invoicing",
        ReferenceId = Guid.NewGuid().ToString(),
        SubTotal = new Amount { Value = 100_000L, Currency = "COP" },
        Tax = new Amount { Value = 19_000L, Currency = "COP" },
        Total = new Amount { Value = 119_000L, Currency = "COP" },
        Description = "Cuota",
        Buyer = new Buyer
        {
            BuyerId = Guid.NewGuid().ToString(),
            Name = "Ana Restrepo",
            Phone = "3001112233",
            Email = "ana@example.com",
            TypeDocument = new TypeDocument { Code = "CC", Name = "Cedula" },
            Document = "1020304050"
        }
    };
}
