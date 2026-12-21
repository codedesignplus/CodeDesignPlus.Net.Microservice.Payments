using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetConnectableGateways;

/// <summary>
/// The gateways the tenant in session can connect its collection account to: the ones the catalog offers in its
/// country, with the credentials each asks for and what each publishes there.
/// </summary>
public record GetConnectableGatewaysQuery : IQuery<List<PaymentGatewayOfferDto>>;

/// <summary>
/// The country is the one of the tenant in session; a gateway of the catalog without an adapter in this service is not
/// offered.
/// </summary>
public class GetConnectableGatewaysQueryHandler(IPaymentGatewayCountryRepository catalog, IPaymentProviderFactory providers, Security.Abstractions.ITenant tenantContext) : IQueryHandler<GetConnectableGatewaysQuery, List<PaymentGatewayOfferDto>>
{
    public async ValueTask<List<PaymentGatewayOfferDto>> Handle(GetConnectableGatewaysQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var country = tenantContext.Country?.Alpha2;

        ApplicationGuard.IsNullOrEmpty(country!, Domain.Errors.CountryIsRequired);

        var offered = await catalog.GetOfferedByCountryAsync(country!, cancellationToken);

        var offers = new List<PaymentGatewayOfferDto>();

        foreach (var entry in offered)
        {
            var gateway = providers.FindGateway(entry.Gateway);

            if (gateway is null)
            {
                continue;
            }

            offers.Add(new PaymentGatewayOfferDto
            {
                Gateway = PaymentGatewayDto.From(gateway, providers.CapabilitiesOf(gateway.Code), ErrorLanguage.Current),
                Terms = PaymentGatewayCountryDto.From(entry)
            });
        }

        return offers;
    }
}
