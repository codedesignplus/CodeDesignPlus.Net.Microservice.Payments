namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.UpdateBeneficiary;

public class UpdateBeneficiaryCommandHandler(IBeneficiaryRepository repository, IBeneficiaryAccountBuilder accounts, IUserContext user) : ICommandHandler<UpdateBeneficiaryCommand>
{
    public async ValueTask<Unit> Handle(UpdateBeneficiaryCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<BeneficiaryAggregate>(request.Id, user.Tenant, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.BeneficiaryNotFound);

        var account = await accounts.BuildAsync(user.Tenant, new BeneficiaryAccountInput(request.BankCode, request.BankName, request.AccountType, request.AccountNumber, request.DocumentType, request.DocumentNumber, request.HolderName, request.IsLegalEntity, request.Email, request.Country, request.Currency, request.SwiftBic, request.Iban, request.RoutingNumber), cancellationToken);

        aggregate.Update(account);

        await repository.UpdateAsync(aggregate, cancellationToken);

        return Unit.Value;
    }
}
