using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentMethod.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using Microsoft.AspNetCore.Authorization;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Payment methods: the ways a payer can pay through a payment provider (card, bank transfer, digital wallet).
/// </summary>
/// <remarks>
/// Reading the list needs no token.
/// </remarks>
/// <param name="mediator">Mediator instance for sending queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Medios de pago")]
public class PaymentMethodController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the payment methods of a provider
    /// </summary>
    /// <remarks>
    /// Returns the active methods of the provider whose type is one of <c>methods</c>. Repeat <c>methods</c> in the
    /// query string for each type, for example <c>methods=1&amp;methods=4</c> for credit cards and bank transfers;
    /// without it, the list comes back empty.
    /// </remarks>
    /// <param name="provider">The code of the payment provider, for example <c>Wompi</c>.</param>
    /// <param name="methods">The types of payment method to return. At least one.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The payment methods of the provider.</returns>
    [HttpGet("{provider}")]
    [Description("Consultar los medios de pago de un proveedor")]
    [AllowAnonymous]
    [ProducesResponseType<List<PaymentMethodDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaymentMethodByProvider(string provider, [FromQuery] List<TypePaymentMethod> methods, CancellationToken cancellationToken)
    {
        var data = await mediator.Send(new GetPaymentMethodsByProviderQuery(provider, methods), cancellationToken);

        return Ok(data);
    }
}
