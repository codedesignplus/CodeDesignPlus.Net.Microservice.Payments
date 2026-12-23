using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// A settlement of the provider is recorded once and announced with what it carried (Kappali pendings/755).
/// </summary>
public class SettlementAggregateTest
{
    private static readonly Guid Tenant = Guid.Parse("bb000000-0000-4000-8000-000000000002");

    /// <summary>
    /// The id derives from the tenant, the provider and the settlement, so a second run lands on the same document.
    /// </summary>
    [Fact]
    public void RecordPaidOut_SameSettlement_HasTheSameId()
    {
        // Act
        var first = Paid();
        var second = Paid();

        // Assert
        Assert.Equal((first.Id, SettlementAggregate.IdFor(Tenant, "Wompi", "3942470")), (second.Id, first.Id));
    }

    /// <summary>
    /// Recording it announces it with the tenant, the transfer and its payments.
    /// </summary>
    [Fact]
    public void RecordPaidOut_Settlement_AnnouncesIt()
    {
        // Act
        var settlement = Paid();

        // Assert
        var announced = Assert.IsType<SettlementPaidOutDomainEvent>(Assert.Single(settlement.GetAndClearEvents()));

        Assert.Equal((Tenant, "3942470", 885_165L, 1), (announced.Tenant, announced.ProviderSettlementId, announced.Amount.Amount, announced.Payments.Count));
    }

    /// <summary>
    /// A settlement without payments of this service is not the tenant's books: it is not recorded.
    /// </summary>
    [Fact]
    public void RecordPaidOut_WithoutPayments_Throws()
    {
        // Act
        var exception = Record.Exception(() => SettlementAggregate.RecordPaidOut(Tenant, "Wompi", "3942470", Instant.FromUtc(2026, 12, 11, 17, 49), Cop(885_165L), "SAVINGS", "6062", []));

        // Assert
        Assert.Equal(Errors.SettlementWithoutPayments.GetCode(), Assert.IsType<CodeDesignPlusException>(exception).Code);
    }

    /// <summary>
    /// A settlement that only moved the money into the gateway's wallet is recorded with its destination and announces nothing:
    /// the money never left the gateway (pendings/660, B3.0).
    /// </summary>
    [Fact]
    public void RecordKeptInGatewayWallet_Settlement_IsNotAnnounced()
    {
        // Act
        var settlement = SettlementAggregate.RecordKeptInGatewayWallet(Tenant, "Wompi", "4245594", Instant.FromUtc(2026, 12, 22, 17, 0), Cop(885_165L), "SAVINGS", "6062", Paid().Payments);

        // Assert
        Assert.Equal((SettlementDestination.GatewayWallet, 0), (settlement.Destination, settlement.GetAndClearEvents().Count));
    }

    /// <summary>
    /// A settlement to the bank says so.
    /// </summary>
    [Fact]
    public void RecordPaidOut_Settlement_GoesToTheBank()
    {
        // Act
        var settlement = Paid();

        // Assert
        Assert.Equal(SettlementDestination.BankAccount, settlement.Destination);
    }

    private static SettlementAggregate Paid() => SettlementAggregate.RecordPaidOut(Tenant, "Wompi", "3942470", Instant.FromUtc(2026, 12, 11, 17, 49), Cop(885_165L), "SAVINGS", "6062",
        [new SettledPayment(Guid.Parse("aa000000-0000-4000-8000-000000000001"), "1584063-1793277348-41424", "Invoicing", Guid.Parse("aa000000-0000-4000-8000-000000000009"), Cop(1_000_000L), Cop(96_500L), Cop(18_335L), Cop(885_165L))]);

    private static Money Cop(long amount) => Money.FromLong(amount, "COP");
}
