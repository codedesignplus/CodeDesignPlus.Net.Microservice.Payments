using System.ComponentModel;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Queries.GetAllDisbursements;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Queries.GetDisbursementById;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Queries.GetDisbursementsByPayment;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Disbursements: the money of a payment paid out to a beneficiary, with the commission kept and the amount that
/// reached the account. Read only; they are created when a payment is approved.
/// </summary>
/// <param name="mediator">Mediator instance for sending queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Desembolsos")]
public class DisbursementController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the disbursements
    /// </summary>
    /// <remarks>
    /// Lists the disbursements of the tenant. Filter, sort and page with the query parameters. For example, the ones
    /// that failed: <c>filters=status=3</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of disbursements.</returns>
    [HttpGet]
    [Description("Consultar los desembolsos")]
    [ProducesResponseType<Pagination<DisbursementDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllDisbursementsQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a disbursement
    /// </summary>
    /// <remarks>
    /// A disbursement that does not exist in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the disbursement.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursement.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar un desembolso por id")]
    [ProducesResponseType<DisbursementDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetDisbursementByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Lists the disbursements of a payment
    /// </summary>
    /// <remarks>
    /// A payment without disbursements returns an empty list.
    /// </remarks>
    /// <param name="paymentId">The identifier of the payment.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursements of the payment.</returns>
    [HttpGet("payment/{paymentId:guid}")]
    [Description("Consultar los desembolsos de un pago")]
    [ProducesResponseType<List<DisbursementDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByPayment(Guid paymentId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetDisbursementsByPaymentQuery(paymentId), cancellationToken);

        return Ok(result);
    }
}
