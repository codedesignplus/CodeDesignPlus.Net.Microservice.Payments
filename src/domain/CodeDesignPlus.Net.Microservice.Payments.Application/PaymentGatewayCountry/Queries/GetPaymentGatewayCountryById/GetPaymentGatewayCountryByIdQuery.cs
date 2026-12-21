using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Queries.GetPaymentGatewayCountryById;

/// <summary>
/// A gateway in the catalog of a country.
/// </summary>
/// <param name="Id">The identifier of the entry.</param>
public record GetPaymentGatewayCountryByIdQuery(Guid Id) : IQuery<PaymentGatewayCountryDto>;

/// <summary>
/// An entry removed from the catalog is answered as if it did not exist.
/// </summary>
public class GetPaymentGatewayCountryByIdQueryHandler(IPaymentGatewayCountryRepository repository) : IQueryHandler<GetPaymentGatewayCountryByIdQuery, PaymentGatewayCountryDto>
{
    public async ValueTask<PaymentGatewayCountryDto> Handle(GetPaymentGatewayCountryByIdQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var entry = await repository.FindAsync<PaymentGatewayCountryAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsTrue(entry is null || entry.IsDeleted, Errors.PaymentGatewayCountryNotFound);

        return PaymentGatewayCountryDto.From(entry!);
    }
}
