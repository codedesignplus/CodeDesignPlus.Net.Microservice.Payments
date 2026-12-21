using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;

/// <summary>
/// Asks to split what a payer paid on behalf of a third party: the platform keeps the commission of the tenant's active
/// rule and the rest stays pending to be paid to the beneficiary.
/// </summary>
/// <remarks>
/// Another service asks for it over gRPC (Kappali pendings/802): a platform service does not listen to the events of a
/// product. The tenant travels in the request because the caller is usually a worker without a user token.
/// </remarks>
/// <param name="Tenant">Tenant whose rule sets the commission and whose beneficiary receives the money.</param>
/// <param name="ReferenceId">Id of what was paid in the calling module; it is also the id of the disbursement.</param>
/// <param name="BeneficiaryUserId">User who receives the money.</param>
/// <param name="Amount">What the payer paid, before the commission.</param>
public record RequestDisbursementCommand(Guid Tenant, Guid ReferenceId, Guid BeneficiaryUserId, Money Amount) : ICommand<DisbursementRequestResult>;

/// <summary>
/// Validator of <see cref="RequestDisbursementCommand"/>.
/// </summary>
public class RequestDisbursementCommandValidator : AbstractValidator<RequestDisbursementCommand>
{
    /// <summary>
    /// The rules of the command.
    /// </summary>
    public RequestDisbursementCommandValidator()
    {
        RuleFor(x => x.Tenant).NotEmpty();
        RuleFor(x => x.ReferenceId).NotEmpty();
        RuleFor(x => x.BeneficiaryUserId).NotEmpty();
        RuleFor(x => x.Amount).NotNull();
        RuleFor(x => x.Amount.Amount).GreaterThan(0).When(x => x.Amount is not null);
    }
}
