using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountMinimumAmount;

/// <summary>
/// Sets the smallest payment the tenant in session accepts online, or clears it.
/// </summary>
/// <param name="MinimumAmount">The minimum in major units (pesos, not cents) with its currency, greater than 0 and not below the provider's; <c>null</c> to keep only the provider's minimum.</param>
public record SetMerchantAccountMinimumAmountCommand(MoneyInput? MinimumAmount) : ICommand<MerchantAccountDto>;

/// <summary>
/// Validator of <see cref="SetMerchantAccountMinimumAmountCommand"/>.
/// </summary>
public class Validator : AbstractValidator<SetMerchantAccountMinimumAmountCommand>
{
    /// <summary>
    /// Initializes the rules of the command.
    /// </summary>
    public Validator()
    {
        RuleFor(x => x.MinimumAmount!.Amount).GreaterThan(0m).When(x => x.MinimumAmount is not null);
        RuleFor(x => x.MinimumAmount!.Currency).NotEmpty().Length(3).When(x => x.MinimumAmount is not null);
    }
}

/// <summary>
/// Converts the minimum to minor units and keeps it on the account, checked against the provider's (error 373). The account
/// must exist (it is born with the tenant) and be connected to a gateway: the floor is the gateway's minimum in the
/// catalog of the tenant's country.
/// </summary>
public class SetMerchantAccountMinimumAmountCommandHandler(IMerchantAccountRepository repository, IUserContext user, IPubSub pubsub, ICurrencyGrpc currencyGrpc, IPaymentGatewayTerms terms, IMerchantAccountViews views) : ICommandHandler<SetMerchantAccountMinimumAmountCommand, MerchantAccountDto>
{
    /// <summary>
    /// Sets the minimum.
    /// </summary>
    /// <param name="request">The minimum, or null to clear it.</param>
    /// <param name="cancellationToken">Token to monitor for cancellation requests.</param>
    /// <returns>The account with its minimums, without secrets.</returns>
    public async ValueTask<MerchantAccountDto> Handle(SetMerchantAccountMinimumAmountCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(user.Tenant, Errors.TenantIsRequired);

        var tenant = user.Tenant;

        var current = await repository.GetByTenantAsync(tenant, cancellationToken);

        ApplicationGuard.IsNull(current, Errors.MerchantAccountNotFound);
        ApplicationGuard.IsNullOrEmpty(current!.Provider!, Errors.MerchantAccountHasNoGateway);

        // Converted with the decimals ms-locations declares for the currency; the floor is the gateway's minimum in that same
        // currency in the catalog of the tenant's country.
        var minimum = request.MinimumAmount is null ? null : await ToMinorUnitsAsync(request.MinimumAmount, cancellationToken);
        var gatewayMinimum = minimum is null ? null : (await terms.FindAsync(current.Provider!, current.Country, minimum.Currency, cancellationToken))?.MinimumCollectAmount;

        MerchantAccountAggregate saved = current!;

        await repository.UpdateWithRetryAsync(async () => (await repository.GetByTenantAsync(tenant, cancellationToken))!, account =>
        {
            saved = account;

            return account.SetMinimumAmount(minimum, gatewayMinimum, user.IdUser);
        }, cancellationToken);

        await pubsub.PublishAsync(saved.GetAndClearEvents(), cancellationToken);

        return await views.ViewAsync(saved, cancellationToken);
    }

    private async Task<Money> ToMinorUnitsAsync(MoneyInput input, CancellationToken cancellationToken)
    {
        var currency = await currencyGrpc.GetCurrencyAsync(code: input.Currency, cancellationToken: cancellationToken);

        return input.ToMoney(currency.DecimalDigits);
    }
}
