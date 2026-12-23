namespace CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Commands.UpdateBank;

/// <summary>
/// Changes a bank of the catalog: its name, its legal id, its kind and whether it is offered. The country and the code
/// do not change.
/// </summary>
/// <param name="Id">The identifier of the bank.</param>
/// <param name="Name">The name people read. <example>Bancolombia</example></param>
/// <param name="LegalId">The legal id of the bank (in Colombia, the NIT without its check digit). Optional. <example>890903938</example></param>
/// <param name="IsElectronicDeposit">Whether it is an electronic deposit or a wallet and not a bank account. <example>false</example></param>
/// <param name="IsActive">Whether it is offered in the forms; an inactive bank keeps the accounts already registered at it. <example>true</example></param>
public record UpdateBankCommand(Guid Id, string Name, string? LegalId, bool IsElectronicDeposit, bool IsActive) : ICommand;

public class UpdateBankCommandValidator : AbstractValidator<UpdateBankCommand>
{
    public UpdateBankCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.LegalId).MaximumLength(30);
    }
}

/// <summary>
/// The beneficiaries at the bank keep its code: a rename or a deactivation does not touch them.
/// </summary>
public class UpdateBankCommandHandler(IBankRepository repository, IUserContext user, IPubSub pubsub) : ICommandHandler<UpdateBankCommand>
{
    public async ValueTask<Unit> Handle(UpdateBankCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var bank = await repository.FindAsync<BanksAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(bank, Errors.BankNotFound);

        bank!.Update(request.Name, request.LegalId, request.IsElectronicDeposit, request.IsActive, user.IdUser);

        await repository.UpdateAsync(bank, cancellationToken);

        await pubsub.PublishAsync(bank.GetAndClearEvents(), cancellationToken);

        return Unit.Value;
    }
}
