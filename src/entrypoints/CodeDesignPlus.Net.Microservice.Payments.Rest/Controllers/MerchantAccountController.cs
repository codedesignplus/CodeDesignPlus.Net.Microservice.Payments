using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.DisconnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ReplaceMerchantAccountKeys;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountFeeSchedule;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountMinimumAmount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ValidateMerchantAccount;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccount;
using CodeDesignPlus.Net.Security.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Collection account: the merchant the tenant of the request has at the payment provider, which receives the money
/// its payers pay online. Connect it with the keys of the provider's panel, set the rates the provider charges and the
/// smallest amount that is collected online.
/// </summary>
/// <remarks>
/// The keys go in and never come back: the responses carry only the public key and the last four characters of each
/// secret.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="user">The user in session, whose tenant owns the account.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Cuenta de recaudo de la copropiedad")]
public class MerchantAccountController(IMediator mediator, IUserContext user) : ControllerBase
{
    /// <summary>
    /// Gets the collection account
    /// </summary>
    /// <remarks>
    /// A tenant that has not connected its keys yet gets an account in status <c>PendingConnection</c>, with the
    /// provider's default rates and minimums. <c>eventsUrl</c> is the webhook URL to configure on the provider's panel.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The collection account, without secrets.</returns>
    [HttpGet]
    [Description("Consultar la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetMerchantAccountQuery(user.Tenant), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Connects the collection account
    /// </summary>
    /// <remarks>
    /// The keys are checked with the provider before anything is stored, and the secrets are kept in a secrets vault. Keys of
    /// the wrong environment for this deployment (test keys in production, for example), keys the provider rejects or
    /// an account that is already connected are rejected with a 400. To change the keys of a connected account, replace
    /// them instead.
    /// </remarks>
    /// <param name="command">The keys of the merchant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The connected account, without secrets.</returns>
    [HttpPost("connect")]
    [Description("Conectar la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Connect([FromBody] ConnectMerchantAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Replaces the keys of the collection account
    /// </summary>
    /// <remarks>
    /// For when the keys were rotated on the provider's panel. The new keys are checked with the provider before they
    /// replace the old ones. Keys that do not work for this deployment or an account that is not connected are rejected
    /// with a 400.
    /// </remarks>
    /// <param name="command">The new keys of the merchant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account with its new keys, without secrets.</returns>
    [HttpPut("keys")]
    [Description("Reemplazar las llaves de la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReplaceKeys([FromBody] ReplaceMerchantAccountKeysCommand command, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Sets the rates of the provider
    /// </summary>
    /// <remarks>
    /// The rates the provider charges the tenant, as its contract says: a default rate and, optionally, one per payment
    /// method. They compute the commission of the payments approved from now on. Percentages go as they are written
    /// (<c>2.65</c> for 2.65 %) and the fixed amount in major units (pesos, not cents); the response gives them back in
    /// basis points and minor units.
    /// </remarks>
    /// <param name="command">The rates.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account with its rates, without secrets.</returns>
    [HttpPut("fee-schedule")]
    [Description("Configurar las tarifas del proveedor de pagos")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetFeeSchedule([FromBody] SetMerchantAccountFeeScheduleCommand command, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Sets the minimum amount collected online
    /// </summary>
    /// <remarks>
    /// The smallest payment the tenant accepts online, in major units (pesos, not cents). It can raise the provider's
    /// minimum, never lower it: a minimum below the provider's is rejected with a 400. Send <c>null</c> to keep only the
    /// provider's minimum.
    /// </remarks>
    /// <param name="command">The minimum, or <c>null</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account with its minimums, without secrets.</returns>
    [HttpPut("minimum-amount")]
    [Description("Configurar el monto mínimo del recaudo en línea")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetMinimumAmount([FromBody] SetMerchantAccountMinimumAmountCommand command, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Checks the keys of the collection account
    /// </summary>
    /// <remarks>
    /// Checks the stored keys with the provider again: the account ends <c>Active</c> when they work and
    /// <c>Invalid</c> when the provider rejects them, with the reason in <c>invalidReasonCode</c> and
    /// <c>invalidReasonMessage</c>. An account that is not connected is rejected with a 400. When the provider does
    /// not answer, it responds 503 and the account is left as it was; try again later.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account after the check, without secrets.</returns>
    [HttpPost("validate")]
    [Description("Verificar las llaves de la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> Validate(CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.Send(new ValidateMerchantAccountCommand(), cancellationToken);

            return Ok(result);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Disconnects the collection account
    /// </summary>
    /// <remarks>
    /// Deletes the keys and leaves the account <c>Disabled</c>: online payments stop until it is connected again. An
    /// account that is not connected is rejected with a 400.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account was disconnected.</returns>
    [HttpDelete]
    [Description("Desconectar la cuenta de recaudo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        await mediator.Send(new DisconnectMerchantAccountCommand(), cancellationToken);

        return NoContent();
    }
}
