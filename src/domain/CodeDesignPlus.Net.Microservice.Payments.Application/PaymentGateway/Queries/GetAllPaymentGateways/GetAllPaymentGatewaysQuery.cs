using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.Queries.GetAllPaymentGateways;

/// <summary>
/// Every gateway this service has an adapter for, with what it can do and the credentials it asks for.
/// </summary>
public record GetAllPaymentGatewaysQuery : IQuery<List<PaymentGatewayDto>>;

/// <summary>
/// Reads the declarations of the adapters, with their texts in the language of the request.
/// </summary>
public class GetAllPaymentGatewaysQueryHandler(IPaymentProviderFactory providers) : IQueryHandler<GetAllPaymentGatewaysQuery, List<PaymentGatewayDto>>
{
    public ValueTask<List<PaymentGatewayDto>> Handle(GetAllPaymentGatewaysQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        List<PaymentGatewayDto> gateways = [.. providers.GetGateways().Select(x => PaymentGatewayDto.From(x, providers.CapabilitiesOf(x.Code), ErrorLanguage.Current)).OrderBy(x => x.Name, StringComparer.Ordinal)];

        return ValueTask.FromResult(gateways);
    }
}
