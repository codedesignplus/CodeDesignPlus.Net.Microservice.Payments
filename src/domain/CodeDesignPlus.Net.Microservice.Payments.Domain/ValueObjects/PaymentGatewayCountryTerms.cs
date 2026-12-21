using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// What a gateway publishes for a country and a currency: whether it is offered, what it charges and the smallest amounts
/// it accepts.
/// </summary>
/// <param name="IsOffered">Whether the tenants of the country can connect this gateway.</param>
/// <param name="CollectFees">What the gateway charges for each collected payment, by payment method when it differs.</param>
/// <param name="PayoutFee">What the gateway charges for each payout; null when it does not pay third parties there.</param>
/// <param name="MinimumCollectAmount">The smallest payment the gateway accepts, in minor units.</param>
/// <param name="MinimumPayoutAmount">The smallest payout the gateway accepts, in minor units; null when it does not pay third parties there.</param>
/// <param name="InstructionsUrl">Where the gateway explains how to open the merchant and get the credentials; null when there is none.</param>
public sealed record PaymentGatewayCountryTerms(bool IsOffered, ProviderFeeSchedule CollectFees, ProviderFeeRate? PayoutFee, Money MinimumCollectAmount, Money? MinimumPayoutAmount, string? InstructionsUrl)
{
    /// <summary>
    /// The tax on the financial movement the gateway withholds on each payout (Colombia's 4×1000), in basis points; null
    /// when the country has none or the gateway does not withhold it. Only estimates a payout: the books take what the
    /// gateway reports.
    /// </summary>
    public int? PayoutTransactionTaxBasisPoints { get; init; }
}
