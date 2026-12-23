using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.Commands.RequestDisbursement;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Queries.GetMerchantAccount;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Commands.InitiatePayment;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payment.Queries.GetPaymentStatus;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.RequestPayout;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.GetPayout;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.QuotePayout;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Google.Protobuf.WellKnownTypes;
using Microsoft.AspNetCore.Authorization;

namespace CodeDesignPlus.Net.Microservice.Payments.gRpc.Services;

/// <summary>
/// The payments contract other services call inside the cluster.
/// </summary>
/// <remarks>
/// <c>GetMerchantAccount</c>, <c>RequestPayout</c>, <c>GetPayout</c> and <c>RequestDisbursement</c> are anonymous because a worker calls them without
/// a user token, so the tenant travels in the request. <c>GetPaymentStatus</c> is anonymous for the same reason: the
/// order reconciliation job of ms-licenses asks for a payment's status without a token, and without a tenant the query
/// looks the payment up by its id alone (pendings/738). That is only safe because this gRPC endpoint is not published
/// outside the cluster: its Service is a ClusterIP and no VirtualService or Ingress routes to it (checked on 28-oct-2026
/// in the Helm values and in the live cluster, pendings/660). Publishing it would expose these five methods. A service
/// identity for internal calls would replace this (pendings/740).
/// </remarks>
public class PaymentService(IMediator mediator, IMapper mapper) : Payment.PaymentBase
{
    public override async Task<InitiatePaymentResponse> InitiatePayment(InitiatePaymentRequest request, ServerCallContext context)
    {
        InfrastructureGuard.IsFalse(Guid.TryParse(request.Id, out _), Errors.InvalidId);

        var command = mapper.Map<InitiatePaymentCommand>(request);

        try
        {
            var response = await mediator.Send(command, context.CancellationToken);

            return mapper.Map<InitiatePaymentResponse>(response);
        }
        catch (CodeDesignPlusException exception) when (TransientFailures.IsTransient(exception))
        {
            // Unavailable, not FailedPrecondition: the module can offer the payment again in a moment.
            throw new RpcException(new Status(StatusCode.Unavailable, $"{exception.Code}: {exception.Message}"));
        }
    }

    [AllowAnonymous]
    public override async Task<GetPaymentStatusResponse> GetPaymentStatus(GetPaymentStatusRequest request, ServerCallContext context)
    {
        InfrastructureGuard.IsFalse(Guid.TryParse(request.Id, out var id), Errors.InvalidId);

        var payment = await mediator.Send(new GetPaymentStatusQuery(id), context.CancellationToken);

        var response = new GetPaymentStatusResponse
        {
            Status = (PaymentStatus)(int)payment.Status,
            Provider = payment.Provider
        };

        if (payment.CapturedAmount is not null)
        {
            response.CapturedAmount = ToAmount(payment.CapturedAmount);
        }

        return response;
    }

    [AllowAnonymous]
    public override async Task<GetMerchantAccountResponse> GetMerchantAccount(GetMerchantAccountRequest request, ServerCallContext context)
    {
        InfrastructureGuard.IsFalse(Guid.TryParse(request.Tenant, out var tenant), Errors.InvalidId);

        var account = await mediator.Send(new GetMerchantAccountQuery(tenant), context.CancellationToken);

        var response = new GetMerchantAccountResponse
        {
            Id = account.Id.ToString(),
            Tenant = account.Tenant.ToString(),
            Provider = account.Provider ?? string.Empty,
            Environment = account.Environment is { } environment ? (MerchantAccountEnvironment)(int)environment : MerchantAccountEnvironment.Unspecified,
            Status = (MerchantAccountStatus)(int)account.Status,
            PayoutsEnabled = account.PayoutsEnabled
        };

        if (account.LastValidatedAt is { } lastValidatedAt)
        {
            response.LastValidatedAt = Timestamp.FromDateTimeOffset(lastValidatedAt.ToDateTimeOffset());
        }

        return response;
    }

    /// <summary>
    /// Pays a third party out of the tenant's collection account (pendings/660, B2.2).
    /// </summary>
    /// <remarks>
    /// What the gateway cannot pay now is the answer, with its reason and its message in every language of the catalog,
    /// and creates nothing; what may succeed on a retry (the gateway or the Vault down) is thrown, and the caller retries
    /// with the same id. A payout the gateway refused once created answers its status failed with the gateway's reason.
    /// </remarks>
    /// <param name="request">The payout.</param>
    /// <param name="context">The call context.</param>
    /// <returns>The payout and its status, or the rejection.</returns>
    [AllowAnonymous]
    public override async Task<RequestPayoutResponse> RequestPayout(RequestPayoutRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out var id) || !Guid.TryParse(request.Tenant, out var tenant) || !Guid.TryParse(request.ReferenceId, out var referenceId) || !Guid.TryParse(request.BeneficiaryId, out var beneficiaryId) || !Guid.TryParse(request.RequestedBy, out var requestedBy) || request.Amount is null || string.IsNullOrWhiteSpace(request.Amount.Currency))
        {
            return PayoutRejected(new RequestPayoutResponse(), PayoutRejection.InvalidRequest, Application.Errors.InvalidRequest);
        }

        var command = new RequestPayoutCommand(id, tenant, request.Module, referenceId, (Domain.Enums.PayoutPurpose)(int)request.Purpose, beneficiaryId, Money.FromLong(request.Amount.Value, request.Amount.Currency), request.Description, requestedBy);

        PayoutRequestResult result;

        try
        {
            result = await mediator.Send(command, context.CancellationToken);
        }
        catch (ValidationException)
        {
            return PayoutRejected(new RequestPayoutResponse(), PayoutRejection.InvalidRequest, Application.Errors.InvalidRequest);
        }

        if (result.Payout is null)
        {
            return PayoutRejected(new RequestPayoutResponse(), (PayoutRejection)(int)result.Rejection, result.Error ?? Application.Errors.InvalidRequest);
        }

        var response = new RequestPayoutResponse
        {
            PayoutId = result.Payout.Id.ToString(),
            Status = (PayoutStatus)(int)result.Payout.Status
        };

        if (result.Payout.FailureReason is not null)
        {
            response.FailureReason = result.Payout.FailureReason;
        }

        return response;
    }

    /// <summary>
    /// Quotes a payout: the estimated tariff and taxes of the gateway, the balance of the source account and what the daily
    /// limit still allows, and whether it can be paid now (pendings/660, B2.2). Creates nothing.
    /// </summary>
    /// <param name="request">The tenant, the amount and, optionally, the beneficiary.</param>
    /// <param name="context">The call context.</param>
    /// <returns>The quote, with its rejection when it cannot be paid now.</returns>
    [AllowAnonymous]
    public override async Task<QuotePayoutResponse> QuotePayout(QuotePayoutRequest request, ServerCallContext context)
    {
        Guid? beneficiaryId = null;

        if (request.HasBeneficiaryId && !string.IsNullOrWhiteSpace(request.BeneficiaryId))
        {
            if (!Guid.TryParse(request.BeneficiaryId, out var parsed))
            {
                return PayoutRejected(new QuotePayoutResponse(), PayoutRejection.InvalidRequest, Application.Errors.InvalidRequest);
            }

            beneficiaryId = parsed;
        }

        if (!Guid.TryParse(request.Tenant, out var tenant) || request.Amount is null || string.IsNullOrWhiteSpace(request.Amount.Currency))
        {
            return PayoutRejected(new QuotePayoutResponse(), PayoutRejection.InvalidRequest, Application.Errors.InvalidRequest);
        }

        var quote = await mediator.Send(new QuotePayoutQuery(tenant, Money.FromLong(request.Amount.Value, request.Amount.Currency), beneficiaryId, request.HasIncludeCollectionsInTransit && request.IncludeCollectionsInTransit), context.CancellationToken);

        var response = new QuotePayoutResponse
        {
            Amount = ToAmount(quote.Amount),
            Fee = ToAmount(quote.Fee),
            FeeTax = ToAmount(quote.FeeTax),
            TransactionTax = ToAmount(quote.TransactionTax),
            Total = ToAmount(quote.Total)
        };

        if (quote.Provider is not null)
        {
            response.Provider = quote.Provider;
        }

        if (quote.SourceBalance is not null)
        {
            response.SourceBalance = ToAmount(quote.SourceBalance);
        }

        if (quote.DailyAvailable is not null)
        {
            response.DailyAvailable = ToAmount(quote.DailyAvailable);
        }

        if (quote.CollectionsInTransit is not null)
        {
            response.CollectionsInTransit = ToAmount(quote.CollectionsInTransit);
        }

        if (quote.Rejection == Application.Payout.Services.PayoutRejection.None)
        {
            return response;
        }

        return PayoutRejected(response, (PayoutRejection)(int)quote.Rejection, quote.Error ?? Application.Errors.InvalidRequest);
    }

    [AllowAnonymous]
    public override async Task<GetPayoutResponse> GetPayout(GetPayoutRequest request, ServerCallContext context)
    {
        InfrastructureGuard.IsFalse(Guid.TryParse(request.Id, out var id), Errors.InvalidId);
        InfrastructureGuard.IsFalse(Guid.TryParse(request.Tenant, out var tenant), Errors.InvalidId);

        var payout = await mediator.Send(new GetPayoutQuery(id, tenant), context.CancellationToken);

        return ToResponse(payout);
    }

    /// <summary>
    /// Splits what a payer paid on behalf of a third party, keeping the commission of the tenant's rule (Kappali pendings/802).
    /// </summary>
    /// <remarks>
    /// It replaces the consumer that listened to an event of ms-invoicing: a platform service does not listen to the events
    /// of a product, the product asks over gRPC. A business rejection is the answer, with its reason and its message in every
    /// language of the catalog, because repeating it gives the same answer until what is missing exists. A request that
    /// cannot be read is rejected the same way, as invalid.
    /// </remarks>
    /// <param name="request">The reference, the beneficiary user, the amount paid and the tenant.</param>
    /// <param name="context">The call context.</param>
    /// <returns>The disbursement with its commission, or the rejection.</returns>
    [AllowAnonymous]
    public override async Task<RequestDisbursementResponse> RequestDisbursement(RequestDisbursementRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Tenant, out var tenant) || !Guid.TryParse(request.ReferenceId, out var referenceId) || !Guid.TryParse(request.BeneficiaryUserId, out var beneficiaryUserId) || request.Amount is null || string.IsNullOrWhiteSpace(request.Amount.Currency))
        {
            return Rejected(DisbursementRejection.InvalidRequest, Application.Errors.InvalidRequest);
        }

        var command = new RequestDisbursementCommand(tenant, referenceId, beneficiaryUserId, Money.FromLong(request.Amount.Value, request.Amount.Currency));

        DisbursementRequestResult result;

        try
        {
            result = await mediator.Send(command, context.CancellationToken);
        }
        catch (ValidationException)
        {
            return Rejected(DisbursementRejection.InvalidRequest, Application.Errors.InvalidRequest);
        }

        if (result.Rejection != Application.Disbursement.Commands.RequestDisbursement.DisbursementRejection.None)
        {
            return Rejected((DisbursementRejection)(int)result.Rejection, result.Error ?? Application.Errors.InvalidRequest);
        }

        return new RequestDisbursementResponse
        {
            DisbursementId = result.DisbursementId.ToString(),
            Commission = new Amount { Value = result.Commission, Currency = result.Currency },
            DisbursedAmount = new Amount { Value = result.DisbursedAmount, Currency = result.Currency },
            AlreadyExisted = result.AlreadyExisted
        };
    }

    /// <summary>
    /// The answer of a rejected disbursement, with the message in every language of the catalog.
    /// </summary>
    private static RequestDisbursementResponse Rejected(DisbursementRejection rejection, Error error)
    {
        var response = new RequestDisbursementResponse { Rejection = rejection, ErrorCode = error.Code };

        foreach (var language in ErrorCatalog.Languages)
        {
            response.ErrorMessages[language] = error.GetMessage(language);
        }

        return response;
    }

    /// <summary>
    /// The answer of a rejected payout request, with the message in every language of the catalog.
    /// </summary>
    private static RequestPayoutResponse PayoutRejected(RequestPayoutResponse response, PayoutRejection rejection, Error error)
    {
        response.Rejection = rejection;
        response.ErrorCode = error.Code;

        foreach (var language in ErrorCatalog.Languages)
        {
            response.ErrorMessages[language] = error.GetMessage(language);
        }

        return response;
    }

    /// <summary>
    /// The answer of a quote the gateway cannot pay now, with the message in every language of the catalog.
    /// </summary>
    private static QuotePayoutResponse PayoutRejected(QuotePayoutResponse response, PayoutRejection rejection, Error error)
    {
        response.Rejection = rejection;
        response.ErrorCode = error.Code;

        foreach (var language in ErrorCatalog.Languages)
        {
            response.ErrorMessages[language] = error.GetMessage(language);
        }

        return response;
    }

    private static GetPayoutResponse ToResponse(PayoutDto payout)
    {
        var response = new GetPayoutResponse
        {
            Id = payout.Id.ToString(),
            Module = payout.Module,
            ReferenceId = payout.ReferenceId.ToString(),
            Purpose = (PayoutPurpose)(int)payout.Purpose,
            Amount = ToAmount(payout.Amount),
            Status = (PayoutStatus)(int)payout.Status
        };

        if (payout.Provider is not null)
        {
            response.Provider = payout.Provider;
        }

        if (payout.ProviderBatchId is not null)
        {
            response.ProviderBatchId = payout.ProviderBatchId;
        }

        if (payout.ProviderTransactionId is not null)
        {
            response.ProviderTransactionId = payout.ProviderTransactionId;
        }

        if (payout.FailureReason is not null)
        {
            response.FailureReason = payout.FailureReason;
        }

        if (payout.FinishedAt is { } finishedAt)
        {
            response.FinishedAt = Timestamp.FromDateTimeOffset(finishedAt.ToDateTimeOffset());
        }

        return response;
    }

    private static Amount ToAmount(Money money) => new() { Value = money.Amount, Currency = money.Currency };
}
