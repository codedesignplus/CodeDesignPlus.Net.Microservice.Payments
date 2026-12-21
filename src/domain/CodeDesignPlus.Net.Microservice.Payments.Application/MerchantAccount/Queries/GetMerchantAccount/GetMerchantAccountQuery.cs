using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccount;

/// <summary>
/// The collection account of a tenant. A tenant without one is answered as waiting for its keys.
/// </summary>
/// <param name="Tenant">The tenant.</param>
public record GetMerchantAccountQuery(Guid Tenant) : IQuery<MerchantAccountDto>;

public class GetMerchantAccountQueryValidator : AbstractValidator<GetMerchantAccountQuery>
{
    public GetMerchantAccountQueryValidator()
    {
        RuleFor(x => x.Tenant).NotEmpty();
    }
}

/// <summary>
/// Answers a tenant without an account as waiting for its gateway, with its country: the gateways it can connect are the
/// ones of the catalog for that country.
/// </summary>
/// <remarks>
/// The country comes from the tenant context the security middleware loads from the tenant directory. A call without
/// that tenant in its header (a worker over gRPC) loads it here from the same directory.
/// </remarks>
public class GetMerchantAccountQueryHandler(IMerchantAccountRepository repository, IUserContext user, Security.Abstractions.ITenant tenantContext, IMerchantAccountViews views) : IQueryHandler<GetMerchantAccountQuery, MerchantAccountDto>
{
    public async ValueTask<MerchantAccountDto> Handle(GetMerchantAccountQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);
        ApplicationGuard.GuidIsEmpty(request.Tenant, Errors.TenantIsRequired);

        var account = await repository.GetByTenantAsync(request.Tenant, cancellationToken);

        if (account is not null)
        {
            return await views.ViewAsync(account, cancellationToken);
        }

        var country = await CountryOfAsync(request.Tenant, cancellationToken);

        return MerchantAccountDto.Pending(request.Tenant, country);
    }

    private async Task<string?> CountryOfAsync(Guid tenant, CancellationToken cancellationToken)
    {
        if (tenantContext.IsLoaded && user.Tenant == tenant)
        {
            return tenantContext.Country?.Alpha2;
        }

        if (tenantContext.IsLoaded)
        {
            // Loaded for another tenant than the one asked about: overwriting it would change the context of the request.
            return null;
        }

        await tenantContext.SetAsync(tenant, cancellationToken);

        return tenantContext.Country?.Alpha2;
    }
}
