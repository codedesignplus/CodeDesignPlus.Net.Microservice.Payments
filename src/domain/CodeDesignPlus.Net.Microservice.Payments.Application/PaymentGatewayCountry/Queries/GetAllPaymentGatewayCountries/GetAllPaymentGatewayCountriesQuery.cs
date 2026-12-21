using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Queries.GetAllPaymentGatewayCountries;

/// <summary>
/// The catalog of gateways by country, filtered, sorted and paged.
/// </summary>
/// <param name="Criteria">Filters, order and paging.</param>
public record GetAllPaymentGatewayCountriesQuery(C.Criteria Criteria) : IQuery<Pagination<PaymentGatewayCountryDto>>;

/// <summary>
/// The catalog belongs to the platform, not to a tenant.
/// </summary>
public class GetAllPaymentGatewayCountriesQueryHandler(IPaymentGatewayCountryRepository repository, IMapper mapper) : IQueryHandler<GetAllPaymentGatewayCountriesQuery, Pagination<PaymentGatewayCountryDto>>
{
    public async ValueTask<Pagination<PaymentGatewayCountryDto>> Handle(GetAllPaymentGatewayCountriesQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var results = await repository.MatchingAsync<PaymentGatewayCountryAggregate>(request.Criteria, cancellationToken);

        return mapper.Map<Pagination<PaymentGatewayCountryDto>>(results);
    }
}
