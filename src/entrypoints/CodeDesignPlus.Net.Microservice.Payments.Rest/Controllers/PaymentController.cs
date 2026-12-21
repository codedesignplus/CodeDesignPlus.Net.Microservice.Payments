using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Commons.EntryPoints.Rest.OpenApi;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Commands.ProcessProviderEvent;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ProcessPayoutEvent;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Commands.RefreshPaymentStatus;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Queries.GetAllPaymentSummaries;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Queries.GetAllPlatformPayments;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Queries.GetPaymentOutcome;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Queries.GetPlatformPaymentById;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Payments: the online charges started for the modules of the platform, how each one ended and the webhook the
/// payment providers post their events to.
/// </summary>
/// <remarks>
/// No operation returns card data, the buyer's document or the raw answers of the provider.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Pagos en línea")]
public class PaymentController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the payments
    /// </summary>
    /// <remarks>
    /// Lists the payments of the tenant, read only. Filter, sort and page with the query parameters. For example, the
    /// ones still in progress, oldest first: <c>filters=status=1&amp;orderBy=createdAt</c>. Of the payment method only
    /// its type is returned, and of the buyer only the name.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of payments.</returns>
    [HttpGet]
    [Description("Consultar los pagos")]
    [ProducesResponseType<Pagination<PaymentSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        // Responde PaymentSummaryDto y no PaymentDto: este no lleva datos de tarjeta, documento del comprador ni las
        // respuestas crudas del proveedor (InitiateResponse y FinalResponse).
        var result = await mediator.Send(new GetAllPaymentSummariesQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Lists the payments of the platform
    /// </summary>
    /// <remarks>
    /// The payments charged to the platform's own collection account: the license orders. Each one comes with the
    /// provider, the payment method, the transaction, the status and the amounts: the gross, the provider's commission,
    /// its tax and the net. Filter, sort and page with the query parameters; the condition of being a platform payment is
    /// always added to the filter.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of platform payments.</returns>
    [HttpGet("platform")]
    [Description("Consultar los pagos de la plataforma")]
    [ProducesResponseType<Pagination<PlatformPaymentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlatformPayments([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllPlatformPaymentsQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a payment of the platform
    /// </summary>
    /// <remarks>
    /// Read it with the <c>paymentId</c> of the license order. A payment that does not exist or is not a platform
    /// payment is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the payment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The platform payment.</returns>
    [HttpGet("platform/{id:guid}")]
    [Description("Consultar un pago de la plataforma por id")]
    [ProducesResponseType<PlatformPaymentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPlatformPaymentById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetPlatformPaymentByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Receives an event of a payment provider
    /// </summary>
    /// <remarks>
    /// The webhook the payment provider posts its events to: one URL for every collection account, the one each
    /// account shows in <c>eventsUrl</c>. It needs no token; the event is trusted only if its signature matches the
    /// secret of the account its reference points to. An event that cannot be trusted is discarded and still answered
    /// with a 200, so the provider stops sending it. When a dependency does not answer, it responds 503 so the provider
    /// sends it again.
    /// </remarks>
    /// <param name="providerName">The code of the provider that posts the event, for example <c>wompi</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The event was received; it was applied only if it could be trusted.</returns>
    [HttpPost("notify/{providerName}")]
    [Description("Recibir un evento de un proveedor de pagos")]
    [AllowAnonymous]
    [ExcludeFromMcp]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Notify(string providerName, CancellationToken cancellationToken)
    {
        // El cuerpo se lee crudo porque la firma se calcula sobre él: no puede pasar por ningún deserializador.
        using var reader = new StreamReader(Request.Body);

        var body = await reader.ReadToEndAsync(cancellationToken);

        try
        {
            await mediator.Send(new ProcessProviderEventCommand(providerName, body), cancellationToken);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Ok();
    }

    /// <summary>
    /// Receives an event of a gateway's payouts
    /// </summary>
    /// <remarks>
    /// The webhook to configure on the gateway's panel for its payouts to third parties, apart from the collection one
    /// (<c>payoutsEventsUrl</c> of the collection account). The event is verified with the payouts events secret of the
    /// account it refers to, from the checksum of the <c>X-Event-Checksum</c> header or, without it, the one of the body;
    /// one that cannot be trusted is discarded. It answers 200 even then, so the gateway does not keep retrying, and 503
    /// when something it depends on does not answer, so the gateway sends it again.
    /// </remarks>
    /// <param name="providerName">The code of the gateway that posts the event, for example <c>wompi</c>.</param>
    /// <param name="checksum">The checksum the gateway sends in the <c>X-Event-Checksum</c> header.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The event was received.</returns>
    [HttpPost("notify/{providerName}/payouts")]
    [Description("Recibir un evento de pagos a terceros de una pasarela")]
    [AllowAnonymous]
    [ExcludeFromMcp]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> NotifyPayouts(string providerName, [FromHeader(Name = "X-Event-Checksum")] string? checksum, CancellationToken cancellationToken)
    {
        // El cuerpo se lee crudo porque la firma se calcula sobre él: no puede pasar por ningún deserializador.
        using var reader = new StreamReader(Request.Body);

        var body = await reader.ReadToEndAsync(cancellationToken);

        try
        {
            await mediator.Send(new ProcessPayoutEventCommand(providerName, body, checksum), cancellationToken);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Ok();
    }

    /// <summary>
    /// Gets how a payment ended
    /// </summary>
    /// <remarks>
    /// For the screen that tells the payer why a payment did not go through: the status, the reason and what the bank
    /// or the provider said. Only a payment of the tenant of the request or one the user started; any other is answered
    /// as if it did not exist, with a 400. It never asks the provider; refresh the payment for that.
    /// </remarks>
    /// <param name="id">The identifier of the payment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How the payment ended.</returns>
    [HttpGet("{id:guid}/outcome")]
    [Description("Consultar el resultado de un pago")]
    [ProducesResponseType<PaymentOutcomeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOutcome(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetPaymentOutcomeQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Refreshes the status of a payment
    /// </summary>
    /// <remarks>
    /// For the page the provider returns the payer to: do not trust what the provider appends to that URL, ask here.
    /// A payment still in progress is checked with the provider first, and it closes if the provider already has a final
    /// answer; a closed payment is returned as it is. A payment that does not exist is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the payment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The status of the payment.</returns>
    [HttpPost("{id:guid}/refresh")]
    [Description("Actualizar el estado de un pago")]
    [ProducesResponseType<PaymentStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RefreshPaymentStatusCommand(id), cancellationToken);

        return Ok(result);
    }
}
