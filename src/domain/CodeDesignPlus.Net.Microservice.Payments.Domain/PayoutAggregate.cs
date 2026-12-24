using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain;

/// <summary>
/// A payment to a third party out of the tenant's collection account, one per request.
/// </summary>
/// <remarks>
/// Its id is the one the calling module generated, so repeating the request does not pay twice. It is closed by the
/// provider's event, never by the request: asking for a payout is not paying it. The provider's batch holds a single
/// transaction, because each request is a payment of its own and is never grouped with others.
/// <para>
/// The provider's events and the reconciliation job will write it at the same time, hence
/// <see cref="IVersionedAggregate"/>.
/// </para>
/// </remarks>
public class PayoutAggregate(Guid id) : AggregateRootBase(id), IVersionedAggregate
{
    /// <inheritdoc/>
    public long Version { get; private set; }

    /// <summary>
    /// Tenant whose collection account pays.
    /// </summary>
    public Guid Tenant { get; private set; }

    /// <summary>
    /// Module that asked for the payout.
    /// </summary>
    public string Module { get; private set; } = null!;

    /// <summary>
    /// Id of what is being paid in the calling module.
    /// </summary>
    public Guid ReferenceId { get; private set; }

    /// <summary>
    /// Why the money leaves the account.
    /// </summary>
    public PayoutPurpose Purpose { get; private set; }

    /// <summary>
    /// Beneficiary registered in this service; its bank account never leaves it.
    /// </summary>
    public Guid BeneficiaryId { get; private set; }

    /// <summary>
    /// Amount to pay, in minor units with its currency.
    /// </summary>
    public Money Amount { get; private set; } = null!;

    /// <summary>
    /// What is being paid, as the module describes it.
    /// </summary>
    public string Description { get; private set; } = null!;

    /// <summary>
    /// User who asked for the payout, kept for the audit trail.
    /// </summary>
    public Guid RequestedBy { get; private set; }

    /// <summary>
    /// Current state of the payout.
    /// </summary>
    public PayoutStatus Status { get; private set; }

    /// <summary>
    /// Code of the provider that pays it, once sent.
    /// </summary>
    public string? Provider { get; private set; }

    /// <summary>
    /// Id of the provider's batch, once sent.
    /// </summary>
    public string? ProviderBatchId { get; private set; }

    /// <summary>
    /// Id of the transaction inside the provider's batch, once sent.
    /// </summary>
    public string? ProviderTransactionId { get; private set; }

    /// <summary>
    /// Reason given by the provider when the payout failed.
    /// </summary>
    public string? FailureReason { get; private set; }

    /// <summary>
    /// When it was sent to the gateway; null while it was not.
    /// </summary>
    public Instant? SubmittedAt { get; private set; }

    /// <summary>
    /// When the gateway applied it (the approval instant), once completed.
    /// </summary>
    public Instant? CompletedAt { get; private set; }

    /// <summary>
    /// When it failed, once failed.
    /// </summary>
    public Instant? FailedAt { get; private set; }

    /// <summary>
    /// What the gateway charged for it, as it reported it; null until it reports it.
    /// </summary>
    public PayoutCharges? Charges { get; private set; }

    /// <summary>
    /// Whether it is still waiting for the gateway: requested, sent or approved, but not decided.
    /// </summary>
    public bool IsOpen => Status is PayoutStatus.Requested or PayoutStatus.AwaitingApproval or PayoutStatus.Processing;

    /// <summary>
    /// Registers the request of a payout.
    /// </summary>
    /// <param name="id">Id generated once by the calling module.</param>
    /// <param name="tenant">Tenant whose collection account pays.</param>
    /// <param name="module">Module that asked for the payout.</param>
    /// <param name="referenceId">Id of what is being paid in the calling module.</param>
    /// <param name="purpose">Why the money leaves the account.</param>
    /// <param name="beneficiaryId">Beneficiary registered in this service.</param>
    /// <param name="amount">Amount to pay.</param>
    /// <param name="description">What is being paid.</param>
    /// <param name="requestedBy">User who asked for the payout.</param>
    /// <returns>The payout in <see cref="PayoutStatus.Requested"/>.</returns>
    public static PayoutAggregate Request(Guid id, Guid tenant, string module, Guid referenceId, PayoutPurpose purpose, Guid beneficiaryId, Money amount, string description, Guid requestedBy)
    {
        DomainGuard.GuidIsEmpty(id, Errors.PayoutIdCannotBeEmpty);
        DomainGuard.GuidIsEmpty(tenant, Errors.MerchantAccountTenantCannotBeEmpty);
        DomainGuard.IsNullOrEmpty(module, Errors.ModuleCannotBeNullOrEmpty);
        DomainGuard.GuidIsEmpty(referenceId, Errors.ReferenceIdCannotBeEmpty);
        DomainGuard.IsFalse(Enum.IsDefined(purpose), Errors.PayoutPurposeIsRequired);
        DomainGuard.GuidIsEmpty(beneficiaryId, Errors.PayoutBeneficiaryIsRequired);
        DomainGuard.IsNull(amount, Errors.AmountCannotBeNull);
        DomainGuard.IsTrue(amount.Amount <= 0, Errors.PayoutAmountMustBePositive);
        DomainGuard.IsNullOrEmpty(description, Errors.DescriptionCannotBeNullOrEmpty);
        DomainGuard.GuidIsEmpty(requestedBy, Errors.PayoutRequestedByCannotBeEmpty);

        var aggregate = new PayoutAggregate(id)
        {
            Tenant = tenant,
            Module = module,
            ReferenceId = referenceId,
            Purpose = purpose,
            BeneficiaryId = beneficiaryId,
            Amount = amount,
            Description = description,
            RequestedBy = requestedBy,
            Status = PayoutStatus.Requested,
            IsActive = true,
            CreatedBy = requestedBy,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        aggregate.AddEvent(PayoutRequestedDomainEvent.Create(id, tenant, module, referenceId, purpose, beneficiaryId, amount, requestedBy));

        return aggregate;
    }

    /// <summary>
    /// Records that the gateway received the payout, with the id of its batch.
    /// </summary>
    /// <param name="provider">Code of the gateway.</param>
    /// <param name="batchId">Id of the batch at the gateway.</param>
    /// <returns><see langword="false"/> when it was already recorded: a retry changes nothing.</returns>
    public bool MarkSubmitted(string provider, string batchId)
    {
        DomainGuard.IsNullOrEmpty(provider, Errors.PaymentProviderIsRequired);
        DomainGuard.IsNullOrEmpty(batchId, Errors.PayoutBatchIdIsRequired);

        if (SubmittedAt is not null)
        {
            return false;
        }

        Provider = provider;
        ProviderBatchId = batchId;
        SubmittedAt = SystemClock.Instance.GetCurrentInstant();
        Status = PayoutStatus.Processing;
        UpdatedAt = SubmittedAt;

        return true;
    }

    /// <summary>
    /// Applies the state the gateway reports. A final state publishes the outcome once; a decided payout never changes.
    /// </summary>
    /// <param name="state">The state as the gateway reports it.</param>
    /// <returns><see langword="false"/> when nothing changed: the event was repeated or the payout was already decided.</returns>
    /// <remarks>
    /// The gateway sends the batch and the transaction events in any order and repeats them; the reconciliation job reads
    /// the same state. Only a move forward counts: a payout waiting for approval may be processed, approved or failed; a
    /// completed or failed one stays as it is.
    /// </remarks>
    public bool ApplyProviderState(ProviderPayoutState state)
    {
        DomainGuard.IsNull(state, Errors.PayoutStateIsRequired);

        if (!IsOpen || state.Status == PayoutStatus.Requested)
        {
            return false;
        }

        var now = SystemClock.Instance.GetCurrentInstant();

        if (!string.IsNullOrWhiteSpace(state.TransactionId))
        {
            ProviderTransactionId = state.TransactionId;
        }

        // A failed payout keeps only what the gateway says it charged for the failure: what an earlier reading reported was
        // what it would charge if it paid, never money that left the account.
        if (state.Charges is not null || state.Status == PayoutStatus.Failed)
        {
            Charges = state.Charges;
        }

        switch (state.Status)
        {
            case PayoutStatus.Completed:
                Status = PayoutStatus.Completed;
                CompletedAt = state.AppliedAt ?? now;
                UpdatedAt = now;

                AddEvent(PayoutCompletedDomainEvent.Create(Id, Tenant, Module, ReferenceId, Purpose, Provider!, ProviderTransactionId, Amount, Charges, CompletedAt.Value));

                return true;

            case PayoutStatus.Failed:
                Status = PayoutStatus.Failed;
                FailedAt = now;
                FailureReason = string.IsNullOrWhiteSpace(state.FailureReason) ? null : state.FailureReason.Trim();
                UpdatedAt = now;

                AddEvent(PayoutFailedDomainEvent.Create(Id, Tenant, Module, ReferenceId, Purpose, Provider, ProviderTransactionId, Amount, FailureReason, Charges, now));

                return true;

            default:
                if (Status == state.Status)
                {
                    return false;
                }

                Status = state.Status;
                UpdatedAt = now;

                return true;
        }
    }

    /// <summary>
    /// The gateway refused the payout when it was sent: nothing left the account and no batch exists.
    /// </summary>
    /// <param name="reason">Why, as the gateway said it.</param>
    /// <returns><see langword="false"/> when the payout was already decided.</returns>
    public bool FailOnSubmission(string? reason) => ApplyProviderState(new ProviderPayoutState(PayoutStatus.Failed, null, null, null, reason));
}
