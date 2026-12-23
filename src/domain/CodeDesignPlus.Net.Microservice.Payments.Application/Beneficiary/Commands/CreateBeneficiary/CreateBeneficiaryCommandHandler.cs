namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.CreateBeneficiary;

public class CreateBeneficiaryCommandHandler(IBeneficiaryRepository repository, IBeneficiaryAccountBuilder accounts, IUserContext user) : ICommandHandler<CreateBeneficiaryCommand>
{
    public async ValueTask<Unit> Handle(CreateBeneficiaryCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var exist = await repository.ExistsAsync<BeneficiaryAggregate>(request.Id, user.Tenant, cancellationToken);

        ApplicationGuard.IsTrue(exist, Errors.BeneficiaryAlreadyExists);

        var account = await accounts.BuildAsync(user.Tenant, new BeneficiaryAccountInput(request.BankCode, request.BankName, request.AccountType, request.AccountNumber, request.DocumentType, request.DocumentNumber, request.HolderName, request.IsLegalEntity, request.Email, request.Country, request.Currency, request.SwiftBic, request.Iban, request.RoutingNumber), cancellationToken);

        var aggregate = BeneficiaryAggregate.Create(request.Id, user.Tenant, request.UserId, account, request.IsOwnAccount);

        await repository.CreateAsync(aggregate, cancellationToken);

        return Unit.Value;
    }
}
