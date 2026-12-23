using System.ComponentModel;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.CreateBeneficiary;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.UpdateBeneficiary;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.DeactivateBeneficiary;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetAllBeneficiaries;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetBeneficiaryById;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetBeneficiaryByUserId;
using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetPayoutBanks;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Beneficiaries: the bank accounts a payout of the tenant reaches. Each beneficiary belongs to the tenant of the request
/// and either to one user or, without a user, to a party the calling product knows (a supplier). The account number is
/// sealed and never answered back: only its last four characters.
/// </summary>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="mapper">Mapper instance for mapping between DTOs and commands.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Beneficiarios de los desembolsos")]
public class BeneficiaryController(IMediator mediator, IMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lists the beneficiaries
    /// </summary>
    /// <remarks>
    /// Lists the beneficiaries of the tenant. Filter, sort and page with the query parameters. For example, the active
    /// ones by holder: <c>filters=isActive=true&amp;orderBy=holderName</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of beneficiaries.</returns>
    [HttpGet]
    [Description("Consultar los beneficiarios")]
    [ProducesResponseType<Pagination<BeneficiaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllBeneficiariesQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Lists the banks a beneficiary can be paid at
    /// </summary>
    /// <remarks>
    /// The active banks of the catalog of the tenant's country, by name; <c>BankCode</c> of a beneficiary takes the
    /// <c>id</c> of one of them, which is its clearing code (in Colombia, the ACH code). The list is the same with or without
    /// a gateway: <c>provider</c> is the gateway the tenant pays third parties through (null without one) and
    /// <c>paidByGateway</c> says whether it pays to each bank. An account at a bank the gateway does not pay to is valid,
    /// and its payments are registered by hand.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The gateway and its banks.</returns>
    [HttpGet("banks")]
    [Description("Consultar los bancos de la pasarela para los beneficiarios")]
    [ProducesResponseType<PayoutBanksDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPayoutBanks(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetPayoutBanksQuery(), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a beneficiary
    /// </summary>
    /// <remarks>
    /// A beneficiary that does not exist in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the beneficiary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The beneficiary.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar un beneficiario por id")]
    [ProducesResponseType<BeneficiaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetBeneficiaryByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets the beneficiary of a user
    /// </summary>
    /// <remarks>
    /// A user without a beneficiary in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="userId">The identifier of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The beneficiary of the user.</returns>
    [HttpGet("user/{userId:guid}")]
    [Description("Consultar el beneficiario de un usuario")]
    [ProducesResponseType<BeneficiaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByUserId(Guid userId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetBeneficiaryByUserIdQuery(userId), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Creates a beneficiary
    /// </summary>
    /// <remarks>
    /// The client generates the identifier. Sending it again with an identifier that already exists is rejected with a
    /// 400, so a retry after a network failure never creates a second beneficiary.
    /// </remarks>
    /// <param name="data">The beneficiary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The beneficiary was created.</returns>
    [HttpPost]
    [Description("Crear un beneficiario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create([FromBody] CreateBeneficiaryDto data, CancellationToken cancellationToken)
    {
        await mediator.Send(mapper.Map<CreateBeneficiaryCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates a beneficiary
    /// </summary>
    /// <remarks>
    /// Replaces the bank account of the beneficiary. The identifier of the route is the one that counts.
    /// </remarks>
    /// <param name="id">The identifier of the beneficiary.</param>
    /// <param name="data">The new data of the beneficiary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The beneficiary was updated.</returns>
    [HttpPut("{id:guid}")]
    [Description("Actualizar un beneficiario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBeneficiaryDto data, CancellationToken cancellationToken)
    {
        var command = mapper.Map<UpdateBeneficiaryCommand>(data) with { Id = id };

        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deactivates a beneficiary
    /// </summary>
    /// <remarks>
    /// The beneficiary stops being active and keeps its data; the disbursements already made to it do not change. A
    /// beneficiary that does not exist in the tenant is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the beneficiary.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The beneficiary was deactivated.</returns>
    [HttpPatch("{id:guid}/deactivate")]
    [Description("Desactivar un beneficiario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeactivateBeneficiaryCommand(id), cancellationToken);

        return NoContent();
    }
}
