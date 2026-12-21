namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.DeletePaymentGatewayCountry;

/// <summary>
/// Removes a gateway from the catalog of a country.
/// </summary>
/// <param name="Id">The identifier of the entry.</param>
public record DeletePaymentGatewayCountryCommand(Guid Id) : ICommand;

public class DeletePaymentGatewayCountryCommandValidator : AbstractValidator<DeletePaymentGatewayCountryCommand>
{
    public DeletePaymentGatewayCountryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

/// <summary>
/// Refused while a tenant of the country has its collection account connected to the gateway: its payments would lose
/// their minimum and their rates (rule 40). To stop offering it to new tenants, mark it as not offered instead.
/// </summary>
public class DeletePaymentGatewayCountryCommandHandler(IPaymentGatewayCountryRepository repository, IMerchantAccountRepository accounts, IUserContext user, IPubSub pubsub) : ICommandHandler<DeletePaymentGatewayCountryCommand>
{
    public async ValueTask<Unit> Handle(DeletePaymentGatewayCountryCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var entry = await repository.FindAsync<PaymentGatewayCountryAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsTrue(entry is null || entry.IsDeleted, Errors.PaymentGatewayCountryNotFound);

        var inUse = await accounts.AnyConnectedToAsync(entry!.Gateway, entry.Country, cancellationToken);

        ApplicationGuard.IsTrue(inUse, Errors.PaymentGatewayCountryIsInUse);

        entry.Delete(user.IdUser);

        await repository.UpdateAsync(entry, cancellationToken);

        await pubsub.PublishAsync(entry.GetAndClearEvents(), cancellationToken);

        return Unit.Value;
    }
}
