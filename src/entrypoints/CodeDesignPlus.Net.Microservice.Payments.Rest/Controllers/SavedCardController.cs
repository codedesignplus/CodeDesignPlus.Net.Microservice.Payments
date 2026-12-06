using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Commands.CreateSavedCard;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Commands.DeleteSavedCard;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Commands.SetDefaultCard;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Queries.GetSavedCardById;
using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Queries.GetSavedCardsByUser;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Saved cards: the cards the user in session keeps to pay faster. Only the token of the payment provider and the
/// masked number are stored; the full number and the security code never reach this service.
/// </summary>
/// <remarks>
/// Every operation works on the cards of the user in session. A card of another user is answered as if it did not
/// exist.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="mapper">Mapper instance for mapping between DTOs and commands.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Tarjetas guardadas")]
public class SavedCardController(IMediator mediator, IMapper mapper) : ControllerBase
{
    /// <summary>
    /// Lists my saved cards
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved cards of the user in session.</returns>
    [HttpGet]
    [Description("Consultar mis tarjetas guardadas")]
    [ProducesResponseType<List<SavedCardDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetSavedCardsByUserQuery(), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a saved card
    /// </summary>
    /// <remarks>
    /// A card that does not exist or belongs to another user is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the card.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The saved card.</returns>
    [HttpGet("{id:guid}")]
    [Description("Consultar una tarjeta guardada por id")]
    [ProducesResponseType<SavedCardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetSavedCardByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Saves a card
    /// </summary>
    /// <remarks>
    /// Send the token the payment provider gave for the card, never the full number. The client generates the
    /// identifier, so the request can be sent again safely after a network failure: a second request with the same
    /// identifier changes nothing.
    /// </remarks>
    /// <param name="data">The card.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The card was saved.</returns>
    [HttpPost]
    [Description("Guardar una tarjeta")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Create([FromBody] CreateSavedCardDto data, CancellationToken cancellationToken)
    {
        await mediator.Send(mapper.Map<CreateSavedCardCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deletes a saved card
    /// </summary>
    /// <remarks>
    /// The card is deleted for good, with the token stored for it. A card that does not exist or
    /// belongs to another user is rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the card.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The card was deleted.</returns>
    [HttpDelete("{id:guid}")]
    [Description("Eliminar una tarjeta guardada")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteSavedCardCommand(id), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Makes a saved card the default one
    /// </summary>
    /// <remarks>
    /// The card the user had as default stops being it. A card that does not exist or belongs to another user is
    /// rejected with a 400.
    /// </remarks>
    /// <param name="id">The identifier of the card.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The card is the default one.</returns>
    [HttpPatch("{id:guid}/default")]
    [Description("Marcar una tarjeta guardada como predeterminada")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new SetDefaultCardCommand(id), cancellationToken);

        return NoContent();
    }
}
