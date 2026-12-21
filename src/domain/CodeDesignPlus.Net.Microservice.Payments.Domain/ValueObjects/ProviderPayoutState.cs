using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// The state of a payout as the gateway reports it, already normalized.
/// </summary>
/// <param name="Status">The normalized status.</param>
/// <param name="TransactionId">The id of the transaction inside the gateway's batch, when it has one.</param>
/// <param name="Charges">What the gateway charged, when it reports it.</param>
/// <param name="AppliedAt">When the gateway applied the transaction (the approval instant), when it says it.</param>
/// <param name="FailureReason">Why it failed, as the gateway says it.</param>
public sealed record ProviderPayoutState(PayoutStatus Status, string? TransactionId, PayoutCharges? Charges, Instant? AppliedAt, string? FailureReason)
{
    /// <summary>
    /// Whether the gateway already decided: the money reached the beneficiary or it never will.
    /// </summary>
    public bool IsFinal => Status is PayoutStatus.Completed or PayoutStatus.Failed;
}
