using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.UpdatePaymentGatewayCountry;

/// <summary>
/// Changes what a gateway publishes in a country: its rates, its minimums, its instructions or whether it is offered. The
/// gateway, the country and the currency do not change.
/// </summary>
/// <param name="Id">The identifier of the entry.</param>
/// <param name="Terms">The new terms; every amount in the currency of the entry.</param>
public record UpdatePaymentGatewayCountryCommand(Guid Id, PaymentGatewayCountryTermsInput Terms) : ICommand;

public class UpdatePaymentGatewayCountryCommandValidator : AbstractValidator<UpdatePaymentGatewayCountryCommand>
{
    public UpdatePaymentGatewayCountryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Terms).NotNull().SetValidator(new PaymentGatewayCountryTermsInputValidator());
    }
}

/// <summary>
/// The collection accounts that did not set their own rates or minimum follow the new terms from the next payment.
/// </summary>
public class UpdatePaymentGatewayCountryCommandHandler(IPaymentGatewayCountryRepository repository, IPaymentProviderFactory providers, ICurrencyGrpc currencyGrpc, IUserContext user, IPubSub pubsub) : ICommandHandler<UpdatePaymentGatewayCountryCommand>
{
    public async ValueTask<Unit> Handle(UpdatePaymentGatewayCountryCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var entry = await repository.FindAsync<PaymentGatewayCountryAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsTrue(entry is null || entry.IsDeleted, Errors.PaymentGatewayCountryNotFound);

        var terms = await PaymentGatewayCountryTermsReader.ReadAsync(request.Terms, entry!.Gateway, providers.CapabilitiesOf(entry.Gateway), currencyGrpc, cancellationToken);

        entry.Update(terms, user.IdUser);

        await repository.UpdateAsync(entry, cancellationToken);

        await pubsub.PublishAsync(entry.GetAndClearEvents(), cancellationToken);

        return Unit.Value;
    }
}
