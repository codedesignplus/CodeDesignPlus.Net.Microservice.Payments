namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.DeactivateBeneficiary;

public class DeactivateBeneficiaryCommandHandler(IBeneficiaryRepository repository, IUserContext user) : ICommandHandler<DeactivateBeneficiaryCommand>
{
    public async ValueTask<Unit> Handle(DeactivateBeneficiaryCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<BeneficiaryAggregate>(request.Id, user.Tenant, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.BeneficiaryNotFound);

        aggregate.Deactivate();

        await repository.UpdateAsync(aggregate, cancellationToken);

        return Unit.Value;
    }
}
