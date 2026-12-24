using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccountStatus;

/// <summary>
/// Where the collection account of a tenant stands, without any credential. A tenant without one is answered as waiting for
/// its keys.
/// </summary>
/// <param name="Tenant">The tenant.</param>
public record GetMerchantAccountStatusQuery(Guid Tenant) : IQuery<MerchantAccountStatusDto>;

/// <summary>
/// Validates the query.
/// </summary>
public class GetMerchantAccountStatusQueryValidator : AbstractValidator<GetMerchantAccountStatusQuery>
{
    /// <summary>
    /// Requires the tenant.
    /// </summary>
    public GetMerchantAccountStatusQueryValidator()
    {
        RuleFor(x => x.Tenant).NotEmpty();
    }
}

/// <summary>
/// Builds the same view of the account and keeps only what tells where it stands, so the status never drifts from the
/// account and nothing of its credentials reaches whoever only follows it.
/// </summary>
public class GetMerchantAccountStatusQueryHandler(IMerchantAccountRepository repository, IMerchantAccountViews views) : IQueryHandler<GetMerchantAccountStatusQuery, MerchantAccountStatusDto>
{
    /// <inheritdoc/>
    public async ValueTask<MerchantAccountStatusDto> Handle(GetMerchantAccountStatusQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(request.Tenant, Errors.TenantIsRequired);

        var account = await repository.GetByTenantAsync(request.Tenant, cancellationToken);

        var view = account is null ? MerchantAccountDto.Pending(request.Tenant, null) : await views.ViewAsync(account, cancellationToken);

        return MerchantAccountStatusDto.From(view);
    }
}
