using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGateway.Queries.GetAllPaymentGateways;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// The payment gateways this service can connect: what each can do and the credentials it asks for, as its adapter
/// declares them. Which ones are offered in each country, and on what terms, is the catalog of gateways by country.
/// </summary>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Pasarelas de pago")]
public class PaymentGatewayController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the payment gateways
    /// </summary>
    /// <remarks>
    /// Every gateway with an adapter in this service: its code, name and description, its capabilities (<c>Collect</c> 1,
    /// <c>Settlements</c> 2, <c>Payouts</c> 3, <c>SendToBank</c> 4, <c>Refunds</c> 5) and its credentials by group
    /// (<c>Collect</c> 1, <c>Payouts</c> 2), each with its key, whether it is secret, whether it tells the environment, its
    /// test and live prefixes or pattern, its maximum length and its texts in the language of the request.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The gateways.</returns>
    [HttpGet]
    [Description("Consultar las pasarelas de pago")]
    [ProducesResponseType<List<PaymentGatewayDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllPaymentGatewaysQuery(), cancellationToken);

        return Ok(result);
    }
}
