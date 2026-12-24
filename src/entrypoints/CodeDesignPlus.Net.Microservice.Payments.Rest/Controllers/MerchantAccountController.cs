using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ConnectMerchantAccountPayouts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.DisconnectMerchantAccountPayouts;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetConnectableGateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetPayoutSourceAccounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.DisconnectMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ReplaceMerchantAccountKeys;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountFeeSchedule;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountMinimumAmount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.ValidateMerchantAccount;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccountStatus;
using CodeDesignPlus.Net.Security.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Rest.Controllers;

/// <summary>
/// Collection account: the merchant the tenant of the request has at a payment gateway, which receives the money its
/// payers pay online and, when the gateway can, pays third parties. Choose the gateway among the ones offered in the
/// tenant's country, connect it with the credentials of its panel, set the rates it charges and the smallest amount that
/// is collected online.
/// </summary>
/// <remarks>
/// The credentials go in and never come back: the responses carry the value of the public ones and only the last four
/// characters of each secret.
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
    /// A tenant that has not connected a gateway yet gets an account in status <c>PendingConnection</c>, without gateway,
    /// rates or minimums: <c>GET gateways</c> lists the ones it can connect. Once connected, <c>eventsUrl</c> and
    /// <c>payoutsEventsUrl</c> are the webhook URLs to configure on the gateway's panel, and the rates and minimums are
    /// the tenant's own or, without them, the ones of the catalog of its gateway in its country.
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
    /// Gets where the collection account stands
    /// </summary>
    /// <remarks>
    /// For whoever follows the account without administering it: the gateway, the merchant, the environment, the status and
    /// its last validation, the rates and minimums, and the same of the payouts with their source account behind a mask. It
    /// carries no credential at all (neither the value of a public key nor the last characters of a secret) and no URL of
    /// the gateway's events; <c>GET</c> on the account brings them for whoever connects it. A tenant that has not connected
    /// a gateway yet gets status <c>PendingConnection</c>.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Where the collection account stands, without credentials.</returns>
    [HttpGet("status")]
    [Description("Consultar el estado de la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetMerchantAccountStatusQuery(user.Tenant), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Lists the gateways the collection account can connect to
    /// </summary>
    /// <remarks>
    /// The ones the catalog offers in the country of the tenant of the request: for each, what it can do, the credentials
    /// it asks for (with their labels, help and steps in the language of the request) and its rates, minimums and
    /// instructions link in that country.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The gateways that can be connected.</returns>
    [HttpGet("gateways")]
    [Description("Consultar las pasarelas que se pueden conectar")]
    [ProducesResponseType<List<PaymentGatewayOfferDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConnectableGateways(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetConnectableGatewaysQuery(), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Connects the collection account
    /// </summary>
    /// <remarks>
    /// Choose one of the gateways of <c>GET gateways</c> and send its collection credentials by the keys it declares. They
    /// are checked against that declaration and with the gateway before anything is stored, and the secret ones are kept
    /// in a secrets vault. The account takes the environment of the credentials (test or live). A gateway not offered in the
    /// tenant's country, a missing or malformed credential, credentials of mixed environments, credentials the gateway
    /// rejects or an account that is already connected are rejected with a 400. To change the credentials of a connected
    /// account, replace them instead; to change the gateway, disconnect it first.
    /// </remarks>
    /// <param name="command">The gateway and its collection credentials.</param>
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
    /// For when the credentials were rotated on the gateway's panel: the collection credentials of the same gateway, by
    /// the keys it declares. They are checked with the gateway before they replace the old ones; the payouts stay
    /// connected. Credentials that do not work or an account that is not connected are rejected with a 400.
    /// </remarks>
    /// <param name="command">The new collection credentials.</param>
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
    /// The rates the gateway charges the tenant, as its contract says, when they differ from the ones of the catalog: a
    /// default rate and, optionally, one per payment method. They compute the commission of the payments approved from now
    /// on. Percentages go as they are written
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
    /// The smallest payment the tenant accepts online, in major units (pesos, not cents). It can raise the minimum of its
    /// gateway in the catalog of its country, never lower it: a minimum below the gateway's is rejected with a 400, and so
    /// is one set before connecting a gateway. Send <c>null</c> to keep only the gateway's minimum.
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
    /// Lists the accounts payouts can be paid from
    /// </summary>
    /// <remarks>
    /// Asks the gateway of the connected account, in its environment, with the payouts credentials about to be connected
    /// (nothing is stored): each account with its type, bank, masked number, status and balance in minor units. The one
    /// with <c>isSuggested</c> is the gateway's own balance (the Wompi Cuenta), where the collected money is. Credentials of
    /// the other environment or rejected ones answer 400; a gateway that does not answer, 503.
    /// </remarks>
    /// <param name="query">The payouts credentials, by the keys the gateway declares.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The source accounts.</returns>
    [HttpPost("payouts/source-accounts")]
    [Description("Consultar las cuentas de origen de los pagos a terceros")]
    [ProducesResponseType<List<PayoutSourceAccountOptionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> GetPayoutSourceAccounts([FromBody] GetPayoutSourceAccountsQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.Send(query, cancellationToken);

            return Ok(result);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Connects the payouts of the collection account
    /// </summary>
    /// <remarks>
    /// The payouts credentials, by the keys the gateway declares, and the source account chosen among the ones of
    /// <c>POST payouts/source-accounts</c>. They are checked with the gateway in the environment of the account before
    /// anything is stored, and the secret ones are kept in a secrets vault. Sending them again replaces the ones there
    /// were. An account that is not connected, a gateway that does not pay third parties, credentials of the other
    /// environment or rejected ones, or a source account the gateway does not list answer 400; a gateway that does not
    /// answer, 503.
    /// </remarks>
    /// <param name="command">The payouts credentials and the source account.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account with its payouts, without secrets.</returns>
    [HttpPut("payouts")]
    [Description("Conectar los pagos a terceros de la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> ConnectPayouts([FromBody] ConnectMerchantAccountPayoutsCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.Send(command, cancellationToken);

            return Ok(result);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Disconnects the payouts of the collection account
    /// </summary>
    /// <remarks>
    /// Deletes the payouts credentials and the source account; the account keeps collecting. An account without payouts
    /// is rejected with a 400.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The account without payouts.</returns>
    [HttpDelete("payouts")]
    [Description("Desconectar los pagos a terceros de la cuenta de recaudo")]
    [ProducesResponseType<MerchantAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DisconnectPayouts(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DisconnectMerchantAccountPayoutsCommand(), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Disconnects the collection account
    /// </summary>
    /// <remarks>
    /// Deletes every credential, collection and payouts, forgets the gateway and leaves the account <c>Disabled</c>: online
    /// payments stop until it is connected again, to the same gateway or to another one. An account that is not connected
    /// is rejected with a 400.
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
