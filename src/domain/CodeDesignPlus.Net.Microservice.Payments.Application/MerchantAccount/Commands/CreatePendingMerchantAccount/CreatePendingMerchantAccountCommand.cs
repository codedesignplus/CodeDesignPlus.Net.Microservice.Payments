namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.CreatePendingMerchantAccount;

/// <summary>
/// Gives a new tenant its collection account, waiting for its gateway and its credentials: the tenant chooses the
/// gateway among the ones of the catalog of its country when it connects.
/// </summary>
/// <param name="Tenant">The new tenant.</param>
/// <param name="Country">ISO 3166-1 alpha-2 country of the tenant.</param>
/// <param name="CreatedBy">Who created the tenant.</param>
public record CreatePendingMerchantAccountCommand(Guid Tenant, string Country, Guid CreatedBy) : ICommand;

public class CreatePendingMerchantAccountCommandValidator : AbstractValidator<CreatePendingMerchantAccountCommand>
{
    public CreatePendingMerchantAccountCommandValidator()
    {
        RuleFor(x => x.Tenant).NotEmpty();
        RuleFor(x => x.Country).NotEmpty().Length(2);
    }
}

/// <summary>
/// Creates the account once: the id derives from the tenant, so a redelivered event finds the account already there
/// and two concurrent deliveries collide on the primary key instead of creating two.
/// </summary>
public class CreatePendingMerchantAccountCommandHandler(IMerchantAccountRepository repository, IPubSub pubsub) : ICommandHandler<CreatePendingMerchantAccountCommand>
{
    public async ValueTask<Unit> Handle(CreatePendingMerchantAccountCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        MerchantAccountAggregate created = null!;

        var written = await repository.UpdateWithRetryAsync(async () => await repository.GetByTenantAsync(request.Tenant, cancellationToken) ?? MerchantAccountAggregate.CreatePending(request.Tenant, request.Country, request.CreatedBy), account =>
        {
            // Already stored: this delivery is a repetition.
            if (account.Version > 0)
            {
                return false;
            }

            created = account;

            return true;
        }, cancellationToken);

        if (!written)
        {
            return Unit.Value;
        }

        await pubsub.PublishAsync(created.GetAndClearEvents(), cancellationToken);

        return Unit.Value;
    }
}
