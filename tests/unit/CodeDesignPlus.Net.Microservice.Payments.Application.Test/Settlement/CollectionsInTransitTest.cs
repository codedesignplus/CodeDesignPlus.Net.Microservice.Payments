using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Commands.SyncSettlements;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Logging.Abstractions;
using Mediator;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Settlement;

/// <summary>
/// What the gateway captured for a tenant and has not yet moved into its account is the net of the payments in no settlement
/// (Kappali pendings/660).
/// </summary>
/// <remarks>
/// Two collections of $ 119.000 with a fee of $ 2.849 and its tax of $ 541,31: one already settled, one still apart.
/// </remarks>
public class CollectionsInTransitTest
{
    private readonly Mock<IMerchantAccountRepository> accounts = new();
    private readonly Mock<IPaymentRepository> payments = new();
    private readonly Mock<ISettlementRepository> settlements = new();
    private readonly Mock<IMediator> mediator = new();
    private readonly List<SyncSettlementsCommand> synced = [];

    private readonly PaymentAggregate settled = Captured();
    private readonly PaymentAggregate apart = Captured();

    public CollectionsInTransitTest()
    {
        accounts.Setup(x => x.GetByTenantAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.ActiveAccount("WOMPI_ACCOUNT"));
        payments.Setup(x => x.GetCapturedSinceAsync(TestData.Tenant, "Wompi", It.IsAny<Instant>(), It.IsAny<CancellationToken>())).ReturnsAsync([settled, apart]);
        settlements.Setup(x => x.GetSettledPaymentIdsAsync(TestData.Tenant, It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([settled.Id]);
        mediator
            .Setup(x => x.Send(It.IsAny<SyncSettlementsCommand>(), It.IsAny<CancellationToken>()))
            .Callback<ICommand<Unit>, CancellationToken>((c, _) => synced.Add((SyncSettlementsCommand)c))
            .ReturnsAsync(Unit.Value);
    }

    /// <summary>
    /// Only the payment in no settlement is in transit, by its net: captured minus the fee and its tax.
    /// </summary>
    [Fact]
    public async Task OfAsync_OnePaymentNotSettled_IsItsNet()
    {
        // Act
        var inTransit = await Service().OfAsync(TestData.Tenant, "COP", CancellationToken.None);

        // Assert
        Assert.Equal(11_900_000L - 284_900L - 54_131L, inTransit!.Amount);
    }

    /// <summary>
    /// The tenant's settlements are read first, so one the gateway just paid is not counted as in transit.
    /// </summary>
    [Fact]
    public async Task OfAsync_ReadsTheTenantsSettlementsFirst()
    {
        // Act
        await Service().OfAsync(TestData.Tenant, "COP", CancellationToken.None);

        // Assert
        Assert.Equal(TestData.Tenant, Assert.Single(synced).Tenant);
    }

    /// <summary>
    /// When the settlements cannot be read, what is in transit is unknown, never a guess.
    /// </summary>
    [Fact]
    public async Task OfAsync_SettlementsCannotBeRead_IsUnknown()
    {
        // Arrange
        mediator.Setup(x => x.Send(It.IsAny<SyncSettlementsCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("gateway down"));

        // Act
        var inTransit = await Service().OfAsync(TestData.Tenant, "COP", CancellationToken.None);

        // Assert
        Assert.Null(inTransit);
    }

    private CollectionsInTransit Service() => new(accounts.Object, payments.Object, settlements.Object, mediator.Object, Options.Create(new PaymentProvidersOptions()), NullLogger<CollectionsInTransit>.Instance);

    private static PaymentAggregate Captured()
    {
        var payment = TestData.Payment();

        payment.SetFinalResponse(PaymentStatus.Succeeded, new Dictionary<string, string?> { ["status"] = "APPROVED" }, Guid.NewGuid().ToString(), Money.FromLong(11_900_000L, "COP"), "CARD", new ProviderFee(Money.FromLong(284_900L, "COP"), Money.FromLong(54_131L, "COP"), ProviderFeeSources.Reported));
        payment.GetAndClearEvents();

        return payment;
    }
}
