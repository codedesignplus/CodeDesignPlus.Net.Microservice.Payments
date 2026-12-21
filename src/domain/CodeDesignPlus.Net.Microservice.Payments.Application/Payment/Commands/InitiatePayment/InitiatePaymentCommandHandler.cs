using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Accounts;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Enums;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Commands.InitiatePayment;

/// <summary>
/// Starts a payment on the collection account that charges it and answers with the provider's hosted page.
/// </summary>
/// <remarks>
/// The provider is the one of the account, not one the caller picks: the tenant's account was routed by its country
/// when it was created, and the platform's account is configured. A caller that names a provider only confirms it.
/// </remarks>
public class InitiatePaymentCommandHandler(IPaymentRepository repository, IUserContext user, IPubSub pubsub, IMerchantCredentialsResolver credentialsResolver, IPaymentProviderFactory providers, IPaymentGatewayTerms terms, IOptions<PaymentProvidersOptions> options)
    : ICommandHandler<InitiatePaymentCommand, InitiatePaymentResponseDto>
{
    public async ValueTask<InitiatePaymentResponseDto> Handle(InitiatePaymentCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        bool exist;

        if (user.Tenant != Guid.Empty)
            exist = await repository.ExistsAsync<PaymentAggregate>(request.Id, user.Tenant, cancellationToken);
        else
            exist = await repository.ExistsAsync<PaymentAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsTrue(exist, Errors.PaymentAlredyExists);

        var credentials = await credentialsResolver.ForNewPaymentAsync(user.Tenant, request.PlatformAccount, cancellationToken);

        ApplicationGuard.IsTrue(!string.IsNullOrWhiteSpace(request.Provider) && !string.Equals(request.Provider, credentials.Provider, StringComparison.OrdinalIgnoreCase), Errors.PaymentProviderDoesNotMatchAccount);

        var collect = providers.GetCollect(credentials.Provider);

        // Below the provider's minimum its page refuses the payment before creating a transaction, and the payment would wait
        // for an answer that never comes (pendings/665). Refused here, before anything is stored.
        // The gateway's minimum is the one of the catalog of the tenant's country (pendings/792); the tenant may have raised it
        // on its collection account (pendings/660); the platform's account only has the gateway's.
        var gatewayMinimum = (await terms.FindAsync(collect.Code, credentials.Country, request.Total.Currency, cancellationToken))?.MinimumCollectAmount;

        var minimum = PaymentGatewayTerms.EffectiveMinimum(gatewayMinimum, credentials.MinimumAmount, request.Total.Currency);

        ApplicationGuard.IsTrue(minimum is not null && request.Total.Value < minimum.Amount, Errors.PaymentBelowProviderMinimum);

        var payment = PaymentAggregate.Create(
            request.Id,
            request.Module,
            request.ReferenceId,
            Money.FromLong(request.SubTotal.Value, request.SubTotal.Currency),
            Money.FromLong(request.Tax.Value, request.Tax.Currency),
            Money.FromLong(request.Total.Value, request.Total.Currency),
            request.Buyer,
            request.Description,
            collect.Code,
            request.PlatformAccount,
            user.Tenant,
            user.IdUser
        );

        await repository.CreateAsync(payment, cancellationToken);

        var returnUrl = ReturnUrlOf(request, payment.Id);

        var expiresAt = SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromTimeSpan(options.Value.CheckoutLifetime));

        var session = await collect.CreateCheckoutAsync(payment, credentials, returnUrl, expiresAt, cancellationToken);

        // Se guarda el mismo instante que se le envió a la página, no uno recalculado: es lo que decide cuándo un cobro sin
        // transacción ya no puede pagarse (pendings/622).
        payment.SetInitiateResponse(new Dictionary<string, string?> { { "redirectUrl", session.RedirectUrl.ToString() } }, expiresAt);

        await repository.UpdateAsync(payment, cancellationToken);

        await pubsub.PublishAsync(payment.GetAndClearEvents(), cancellationToken);

        return new InitiatePaymentResponseDto
        {
            PaymentId = payment.Id,
            Success = true,
            NextAction = NextActionType.Redirect,
            RedirectUrl = session.RedirectUrl.ToString()
        };
    }

    /// <summary>
    /// The page the provider returns to, with the id of the payment in this service.
    /// </summary>
    /// <remarks>
    /// The return page asks this service for the status by that id and never reads what the provider appends (Wompi
    /// adds its transaction id): those parameters are not signed, so they cannot be trusted.
    /// </remarks>
    private Uri ReturnUrlOf(InitiatePaymentCommand request, Guid paymentId)
    {
        var url = string.IsNullOrWhiteSpace(request.ReturnUrl) ? options.Value.DefaultReturnUrl.ToString() : request.ReturnUrl;

        return new Uri(Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(url, "paymentId", paymentId.ToString()));
    }
}
