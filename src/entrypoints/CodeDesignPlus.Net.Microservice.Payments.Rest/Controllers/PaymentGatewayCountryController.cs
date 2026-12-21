using System.ComponentModel;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.CreatePaymentGatewayCountry;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.DeletePaymentGatewayCountry;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands.UpdatePaymentGatewayCountry;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Queries.GetAllPaymentGatewayCountries;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Queries.GetPaymentGatewayCountryById;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// The catalog of gateways by country and currency: which gateways the organizations of each country can connect, what
/// each charges there for collecting and for paying third parties, its minimums and where it explains how to open the
/// merchant. An organization that sets no rates or minimum of its own uses these.
/// </summary>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Catálogo de pasarelas por país")]
public class PaymentGatewayCountryController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the catalog of gateways by country
    /// </summary>
    /// <remarks>
    /// Filtered, sorted and paged with the criteria (for example <c>filters=Country=CO</c>). Rates come in basis points and
    /// amounts in minor units.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entries of the catalog.</returns>
    [HttpGet]
    [Description("Consultar el catálogo de pasarelas por país")]
    [ProducesResponseType<Pagination<PaymentGatewayCountryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllPaymentGatewayCountriesQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a gateway of the catalog
    /// </summary>
    /// <remarks>
    /// One that does not exist or was removed is answered with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the entry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entry.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar una pasarela del catálogo")]
    [ProducesResponseType<PaymentGatewayCountryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetPaymentGatewayCountryByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Adds a gateway to the catalog of a country
    /// </summary>
    /// <remarks>
    /// The gateway is one of <c>GET api/PaymentGateway</c>; it enters once per country and currency. Percentages go as they
    /// are written (<c>2.65</c> for 2.65 %) and amounts in major units with the currency of the entry. Payout terms are
    /// rejected for a gateway that does not pay third parties. Repeating the request with the same id ends without
    /// creating anything.
    /// </remarks>
    /// <param name="command">The gateway, its country, its currency and its terms.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The gateway was added.</returns>
    [HttpPost]
    [Description("Agregar una pasarela al catálogo de un país")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create([FromBody] CreatePaymentGatewayCountryCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Changes the terms of a gateway in a country
    /// </summary>
    /// <remarks>
    /// Whether it is offered, its rates, its minimums and its instructions link; the gateway, the country and the currency
    /// do not change. The organizations without rates or a minimum of their own follow the new ones from their next
    /// payment.
    /// </remarks>
    /// <param name="id">The identifier of the entry.</param>
    /// <param name="terms">The new terms.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The terms were changed.</returns>
    [HttpPut("{id:guid}")]
    [Description("Actualizar una pasarela del catálogo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] PaymentGatewayCountryTermsInput terms, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdatePaymentGatewayCountryCommand(id, terms), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Removes a gateway from the catalog of a country
    /// </summary>
    /// <remarks>
    /// Rejected with a 400 while an organization of the country has its collection account connected to the gateway: mark
    /// it as not offered instead, so no new organization connects it.
    /// </remarks>
    /// <param name="id">The identifier of the entry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The gateway was removed.</returns>
    [HttpDelete("{id:guid}")]
    [Description("Eliminar una pasarela del catálogo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeletePaymentGatewayCountryCommand(id), cancellationToken);

        return NoContent();
    }
}
