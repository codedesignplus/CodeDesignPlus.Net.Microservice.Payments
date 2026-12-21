using Microsoft.Extensions.Logging;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;

/// <summary>
/// Creates the pending disbursement of a payment made on behalf of a third party, with the commission of the tenant's
/// active rule.
/// </summary>
/// <remarks>
/// <para>
/// It replaces the consumer of <c>DisbursementRequiredDomainEvent</c>, which listened to ms-invoicing (Kappali pendings/802)
/// and, without a beneficiary, only logged a warning and dropped the message. Now the rejection is the answer, and the
/// caller keeps it where its user can see it.
/// </para>
/// <para>
/// The reference is the id of the disbursement: a repeated request answers the one already created, and two concurrent
/// ones collide on the primary key and the second reads the first.
/// </para>
/// </remarks>
/// <param name="beneficiaryRepository">The beneficiaries.</param>
/// <param name="ruleRepository">The disbursement rules.</param>
/// <param name="disbursementRepository">The disbursements.</param>
/// <param name="pubsub">The bus.</param>
/// <param name="logger">The log.</param>
public class RequestDisbursementCommandHandler(IBeneficiaryRepository beneficiaryRepository, IDisbursementRuleRepository ruleRepository, IDisbursementRepository disbursementRepository, IPubSub pubsub, ILogger<RequestDisbursementCommandHandler> logger) : ICommandHandler<RequestDisbursementCommand, DisbursementRequestResult>
{
    /// <inheritdoc/>
    public async ValueTask<DisbursementRequestResult> Handle(RequestDisbursementCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var existing = await disbursementRepository.FindAsync<DisbursementAggregate>(request.ReferenceId, request.Tenant, cancellationToken);

        if (existing is not null)
        {
            return DisbursementRequestResult.From(existing, alreadyExisted: true);
        }

        var beneficiary = await beneficiaryRepository.GetByUserIdAsync(request.BeneficiaryUserId, request.Tenant, cancellationToken);

        if (beneficiary is null)
        {
            logger.LogInformation("User {UserId} has no beneficiary in tenant {Tenant}: the disbursement of {ReferenceId} is rejected.", request.BeneficiaryUserId, request.Tenant, request.ReferenceId);

            return DisbursementRequestResult.Rejected(DisbursementRejection.NoBeneficiary, Errors.BeneficiaryIsNotRegistered, request.Amount.Currency);
        }

        var rule = await ruleRepository.GetActiveByTenantAsync(request.Tenant, cancellationToken);

        // Without a rule the platform keeps nothing: the same as the consumer it replaces.
        var commission = rule?.CalculateCommission(request.Amount.Amount) ?? 0;
        var disbursedAmount = request.Amount.Amount - commission;

        if (disbursedAmount <= 0)
        {
            logger.LogWarning("The commission {Commission} of tenant {Tenant} takes the whole amount {Amount} of {ReferenceId}: the disbursement is rejected.", commission, request.Tenant, request.Amount.Amount, request.ReferenceId);

            return DisbursementRequestResult.Rejected(DisbursementRejection.InvalidRequest, Errors.CommissionTakesTheWholeAmount, request.Amount.Currency);
        }

        // The payment id is the reference too: it is what was paid.
        var disbursement = DisbursementAggregate.Create(request.ReferenceId, request.ReferenceId, beneficiary.Id, request.BeneficiaryUserId, request.Amount.Amount, commission, disbursedAmount, request.Amount.Currency, request.Tenant);

        var created = await disbursementRepository.CreateIfAbsentAsync(disbursement, cancellationToken);

        if (!created)
        {
            var stored = await disbursementRepository.FindAsync<DisbursementAggregate>(request.ReferenceId, request.Tenant, cancellationToken);

            // The id is taken by a disbursement of another tenant: the reference is not this tenant's to split.
            if (stored is null)
            {
                return DisbursementRequestResult.Rejected(DisbursementRejection.InvalidRequest, Errors.DisbursementAlreadyExists, request.Amount.Currency);
            }

            return DisbursementRequestResult.From(stored, alreadyExisted: true);
        }

        await pubsub.PublishAsync(disbursement.GetAndClearEvents(), cancellationToken);

        logger.LogInformation("Disbursement {DisbursementId} created. Amount: {Amount}, commission: {Commission}, disbursed: {Disbursed}, beneficiary: {BeneficiaryId}.", disbursement.Id, request.Amount.Amount, commission, disbursedAmount, beneficiary.Id);

        return DisbursementRequestResult.From(disbursement, alreadyExisted: false);
    }
}
