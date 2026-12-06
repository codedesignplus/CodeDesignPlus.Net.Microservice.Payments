using System.ComponentModel;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Commands.CreateDisbursementRule;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Commands.UpdateDisbursementRule;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Commands.DeactivateDisbursementRule;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Queries.GetAllDisbursementRules;
using CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Queries.GetDisbursementRuleById;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Disbursement rules: the commission the platform keeps when it pays the money of a payment out to a beneficiary,
/// as a fixed amount or as a percentage.
/// </summary>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="mapper">Mapper instance for mapping between DTOs and commands.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Reglas de desembolso")]
public class DisbursementRuleController(IMediator mediator, IMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lists the disbursement rules
    /// </summary>
    /// <remarks>
    /// Lists the rules of the tenant. Filter, sort and page with the query parameters. For example, the active ones:
    /// <c>filters=isActive=true</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of disbursement rules.</returns>
    [HttpGet]
    [Description("Consultar las reglas de desembolso")]
    [ProducesResponseType<Pagination<DisbursementRuleDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllDisbursementRulesQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a disbursement rule
    /// </summary>
    /// <remarks>
    /// A rule that does not exist in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the rule.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursement rule.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar una regla de desembolso por id")]
    [ProducesResponseType<DisbursementRuleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetDisbursementRuleByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Creates a disbursement rule
    /// </summary>
    /// <remarks>
    /// Send the fixed commission when the type is <c>Fixed</c> and the percentage when it is <c>Percentage</c>. Amounts
    /// go in major units (pesos, not cents); the response gives them back in minor units. The client generates the
    /// identifier; an identifier that already exists is rejected with a 400.
    /// </remarks>
    /// <param name="data">The rule.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursement rule was created.</returns>
    [HttpPost]
    [Description("Crear una regla de desembolso")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create([FromBody] CreateDisbursementRuleDto data, CancellationToken cancellationToken)
    {
        await mediator.Send(mapper.Map<CreateDisbursementRuleCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates a disbursement rule
    /// </summary>
    /// <remarks>
    /// Replaces the commission of the rule; it applies to the disbursements made from now on. The identifier of the
    /// route is the one that counts.
    /// </remarks>
    /// <param name="id">The identifier of the rule.</param>
    /// <param name="data">The new data of the rule.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursement rule was updated.</returns>
    [HttpPut("{id:guid}")]
    [Description("Actualizar una regla de desembolso")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDisbursementRuleDto data, CancellationToken cancellationToken)
    {
        var command = mapper.Map<UpdateDisbursementRuleCommand>(data) with { Id = id };

        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deactivates a disbursement rule
    /// </summary>
    /// <remarks>
    /// The rule stops being active and keeps its data. A rule that does not exist in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the rule.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The disbursement rule was deactivated.</returns>
    [HttpPatch("{id:guid}/deactivate")]
    [Description("Desactivar una regla de desembolso")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeactivateDisbursementRuleCommand(id), cancellationToken);

        return NoContent();
    }
}
