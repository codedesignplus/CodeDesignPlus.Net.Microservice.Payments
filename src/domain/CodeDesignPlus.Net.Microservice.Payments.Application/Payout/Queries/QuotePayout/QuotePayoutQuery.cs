using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Queries.QuotePayout;

/// <summary>
/// Quotes a payout of a tenant: what it would cost and whether its gateway can pay it now. Creates nothing.
/// </summary>
/// <param name="Tenant">The tenant whose account would pay.</param>
/// <param name="Amount">What reaches the beneficiary.</param>
/// <param name="BeneficiaryId">The beneficiary, when known.</param>
public record QuotePayoutQuery(Guid Tenant, Money Amount, Guid? BeneficiaryId) : IQuery<PayoutQuote>;

/// <summary>
/// Quotes a payout of a tenant.
/// </summary>
public class QuotePayoutQueryHandler(IPayoutQuoter quoter) : IQueryHandler<QuotePayoutQuery, PayoutQuote>
{
    public async ValueTask<PayoutQuote> Handle(QuotePayoutQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        return await quoter.QuoteAsync(request.Tenant, request.Amount, request.BeneficiaryId, cancellationToken);
    }
}
