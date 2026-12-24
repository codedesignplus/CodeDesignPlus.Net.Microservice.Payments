using CodeDesignPlus.Net.Microservice.Payments.Domain;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.Test;

/// <summary>
/// A payout follows what the gateway reports and publishes its outcome once (pendings/660, B2.3).
/// </summary>
public class PayoutAggregateTest
{
    private static readonly Guid Tenant = Guid.Parse("bb000000-0000-4000-8000-000000000002");

    [Fact]
    public void ApplyProviderState_CompletedTwice_PublishesTheOutcomeOnce()
    {
        // Arrange
        var payout = Submitted();
        var state = new ProviderPayoutState(PayoutStatus.Completed, "trx-1", Charges(), Instant.FromUtc(2026, 12, 22, 15, 0), null);

        // Act
        payout.ApplyProviderState(state);
        payout.ApplyProviderState(state);

        // Assert
        Assert.Single(payout.GetAndClearEvents().OfType<PayoutCompletedDomainEvent>());
    }

    [Fact]
    public void ApplyProviderState_Completed_CarriesTheChargesAndTheInstantTheGatewayReported()
    {
        // Arrange
        var payout = Submitted();
        var appliedAt = Instant.FromUtc(2026, 12, 22, 15, 0);

        // Act
        payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.Completed, "trx-1", Charges(), appliedAt, null));

        // Assert
        var completed = payout.GetAndClearEvents().OfType<PayoutCompletedDomainEvent>().Single();
        Assert.Equal((appliedAt, "trx-1", 663_863L, Charges()), (completed.CompletedAt, completed.ProviderTransactionId, completed.Charges!.ChargesAmount(), completed.Charges));
    }

    [Fact]
    public void ApplyProviderState_PendingApproval_WaitsWithoutPublishing()
    {
        // Arrange
        var payout = Submitted();

        // Act
        payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.AwaitingApproval, null, null, null, null));

        // Assert
        Assert.Equal((PayoutStatus.AwaitingApproval, true, 0), (payout.Status, payout.IsOpen, payout.GetAndClearEvents().Count));
    }

    [Fact]
    public void ApplyProviderState_FailedAfterCompleted_IsIgnored()
    {
        // Arrange
        var payout = Submitted();
        payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.Completed, "trx-1", Charges(), Instant.FromUtc(2026, 12, 22, 15, 0), null));
        payout.GetAndClearEvents();

        // Act
        var changed = payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.Failed, "trx-1", null, null, "late"));

        // Assert
        Assert.Equal((false, PayoutStatus.Completed), (changed, payout.Status));
    }

    [Fact]
    public void ApplyProviderState_FailedAfterAReadingWithCharges_PublishesTheFailureWithoutThem()
    {
        // Arrange: while it was processing the gateway reported what it would charge; then the bank rejected it (24-dic-2026).
        var payout = Submitted();
        payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.Processing, "trx-1", Charges(), null, null));
        payout.GetAndClearEvents();

        // Act
        payout.ApplyProviderState(new ProviderPayoutState(PayoutStatus.Failed, "trx-1", null, null, "El número de identificación no coincide con el de la cuenta indicada"));

        // Assert
        var failed = payout.GetAndClearEvents().OfType<PayoutFailedDomainEvent>().Single();
        Assert.Equal((true, true), (payout.Charges is null, failed.Charges is null));
    }

    [Fact]
    public void FailOnSubmission_RefusedByTheGateway_PublishesTheFailureWithItsReason()
    {
        // Arrange
        var payout = Requested();

        // Act
        payout.FailOnSubmission("EXC_010 Saldo insuficiente");

        // Assert
        var failed = payout.GetAndClearEvents().OfType<PayoutFailedDomainEvent>().Single();
        Assert.Equal((PayoutStatus.Failed, "EXC_010 Saldo insuficiente"), (payout.Status, failed.FailureReason));
    }

    [Fact]
    public void MarkSubmitted_Twice_KeepsTheFirstBatch()
    {
        // Arrange
        var payout = Requested();
        payout.MarkSubmitted("Wompi", "batch-1");

        // Act
        var changed = payout.MarkSubmitted("Wompi", "batch-2");

        // Assert
        Assert.Equal((false, "batch-1"), (changed, payout.ProviderBatchId));
    }

    private static PayoutCharges Charges() => new(Money.FromLong(184_900L, "COP"), Money.FromLong(200_000L, "COP"), Money.FromLong(73_131L, "COP"), Money.FromLong(205_832L, "COP"), Money.FromLong(50_663_863L, "COP"));

    private static PayoutAggregate Requested()
    {
        var payout = PayoutAggregate.Request(Guid.NewGuid(), Tenant, "Expenses", Guid.NewGuid(), PayoutPurpose.Expense, Guid.NewGuid(), Money.FromLong(50_000_000L, "COP"), "Pago de aseo", Guid.NewGuid());

        payout.GetAndClearEvents();

        return payout;
    }

    private static PayoutAggregate Submitted()
    {
        var payout = Requested();

        payout.MarkSubmitted("Wompi", "batch-1");

        return payout;
    }
}
