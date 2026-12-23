using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Queries.GetAllBanks;

/// <summary>
/// The catalog of banks, filtered, sorted and paged (for example <c>filters=Country=CO</c>).
/// </summary>
/// <param name="Criteria">Filters, order and paging.</param>
public record GetAllBanksQuery(C.Criteria Criteria) : IQuery<Pagination<BankDto>>;

/// <summary>
/// The catalog belongs to the platform, not to a tenant.
/// </summary>
public class GetAllBanksQueryHandler(IBankRepository repository, IMapper mapper) : IQueryHandler<GetAllBanksQuery, Pagination<BankDto>>
{
    public async ValueTask<Pagination<BankDto>> Handle(GetAllBanksQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var results = await repository.MatchingAsync<BanksAggregate>(request.Criteria, cancellationToken);

        return mapper.Map<Pagination<BankDto>>(results);
    }
}
