using System.ComponentModel;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Commands.CreateBank;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Commands.UpdateBank;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Queries.GetBankById;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// The catalog of banks by country: where a beneficiary keeps its account. Each bank is keyed by its clearing code in its
/// country (in Colombia, the ACH code), which is what a beneficiary stores; each gateway translates it to its own id when
/// it pays. Banks are never deleted: they are deactivated.
/// </summary>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Catálogo de bancos")]
public class BankController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the catalog of banks
    /// </summary>
    /// <remarks>
    /// Filtered, sorted and paged with the criteria, for example the active banks of Colombia by name:
    /// <c>filters=Country=CO|IsActive=true&amp;orderBy=Name</c>. To choose the bank of a beneficiary use
    /// <c>GET api/Beneficiary/banks</c>, which also says whether the gateway pays to each one.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of banks.</returns>
    [HttpGet]
    [Description("Consultar el catálogo de bancos")]
    [ProducesResponseType<Pagination<BankDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllBanksQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a bank of the catalog
    /// </summary>
    /// <remarks>
    /// One that does not exist is answered with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the bank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The bank.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar un banco del catálogo")]
    [ProducesResponseType<BankDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetBankByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Adds a bank to the catalog of a country
    /// </summary>
    /// <remarks>
    /// A bank enters once per country and code; another with the same code in the same country is rejected with a 400.
    /// Repeating the request with the same id ends without creating anything. The country and the code do not change
    /// afterwards.
    /// </remarks>
    /// <param name="command">The bank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The bank was added.</returns>
    [HttpPost]
    [Description("Agregar un banco al catálogo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create([FromBody] CreateBankCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Changes a bank of the catalog
    /// </summary>
    /// <remarks>
    /// Its name, its legal id, whether it is an electronic deposit and whether it is active. The identifier of the route is
    /// the one that counts. An inactive bank is no longer offered for new accounts; the accounts already registered at it
    /// keep it.
    /// </remarks>
    /// <param name="id">The identifier of the bank.</param>
    /// <param name="command">The new data of the bank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The bank was changed.</returns>
    [HttpPut("{id:guid}")]
    [Description("Actualizar un banco del catálogo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBankCommand command, CancellationToken cancellationToken)
    {
        await mediator.Send(command with { Id = id }, cancellationToken);

        return NoContent();
    }
}
