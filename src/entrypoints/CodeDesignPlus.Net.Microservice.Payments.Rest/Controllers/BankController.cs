using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.DataTransferObjects;
using Microsoft.AspNetCore.Authorization;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Banks: the banks of the country that the payment provider can pay to, for the forms that ask for a bank account.
/// </summary>
/// <remarks>
/// Reading the list needs no token.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Bancos")]
public class BankController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the banks
    /// </summary>
    /// <remarks>
    /// Each bank says whether it is active; offer only the active ones in new forms. Use the <c>code</c> of the bank
    /// when another operation asks for it.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The banks.</returns>
    [HttpGet]
    [Description("Consultar los bancos")]
    [AllowAnonymous]
    [ProducesResponseType<List<BanksDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllBanks(CancellationToken cancellationToken)
    {
        var data = await mediator.Send(new GetAllBanksQuery(), cancellationToken);

        return Ok(data);
    }
}
