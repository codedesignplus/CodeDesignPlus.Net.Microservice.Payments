using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Settlement.Services;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.QuotePayout;

/// <summary>
/// Quotes a payout of a tenant: what it would cost and whether its gateway can pay it now. Creates nothing.
/// </summary>
/// <param name="Tenant">The tenant whose account would pay.</param>
/// <param name="Amount">What reaches the beneficiary.</param>
/// <param name="BeneficiaryId">The beneficiary, when known.</param>
/// <param name="IncludeCollectionsInTransit">Also report the collections the gateway has not yet moved into the source account (Kappali pendings/660).</param>
public record QuotePayoutQuery(Guid Tenant, Money Amount, Guid? BeneficiaryId, bool IncludeCollectionsInTransit = false) : IQuery<PayoutQuote>;

/// <summary>
/// Quotes a payout of a tenant.
/// </summary>
public class QuotePayoutQueryHandler(IPayoutQuoter quoter, ICollectionsInTransit inTransit) : IQueryHandler<QuotePayoutQuery, PayoutQuote>
{
    public async ValueTask<PayoutQuote> Handle(QuotePayoutQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var quote = await quoter.QuoteAsync(request.Tenant, request.Amount, request.BeneficiaryId, cancellationToken);

        if (!request.IncludeCollectionsInTransit)
        {
            return quote;
        }

        return quote with { CollectionsInTransit = await inTransit.OfAsync(request.Tenant, request.Amount.Currency, cancellationToken) };
    }
}
