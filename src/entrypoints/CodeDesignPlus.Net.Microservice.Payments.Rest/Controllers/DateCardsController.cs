using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.DateCards.Queries.GetDateCards;
using Microsoft.AspNetCore.Authorization;
using CodeDesignPlus.Net.Microservice.Payments.Application.DateCards.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Card expiration dates: the months a card form can offer as its expiration date.
/// </summary>
/// <remarks>
/// Reading the list needs no token.
/// </remarks>
/// <param name="mediator">Mediator instance for sending queries.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Fechas de vencimiento de tarjetas")]
public class DateCardsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Lists the card expiration dates
    /// </summary>
    /// <remarks>
    /// Returns every month from the current one (in UTC) to the end of the ninth year after it, oldest first, with
    /// the month and the year as text (<c>07</c>, <c>2027</c>).
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The expiration dates.</returns>
    [HttpGet]
    [Description("Consultar las fechas de vencimiento de tarjetas")]
    [AllowAnonymous]
    [ProducesResponseType<List<DateCardsDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDateCards(CancellationToken cancellationToken)
    {
        var query = new GetDateCardsQuery();
        var dateCards = await mediator.Send(query, cancellationToken);

        return Ok(dateCards);
    }
}
