using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// What the gateway charged for a payout, exactly as it reported it, in minor units of the payout's currency.
/// </summary>
/// <remarks>
/// Nothing here is calculated by this service: the estimate of the catalog only serves to tell beforehand whether the
/// money is enough. The gateway's report is what the books take.
/// </remarks>
/// <param name="Fee">The fixed part of the tariff.</param>
/// <param name="DynamicFee">The part of the tariff proportional to the amount.</param>
/// <param name="FeeTax">The tax on the tariff (VAT).</param>
/// <param name="TransactionTax">The tax on the financial movement the gateway withholds, when the country has one.</param>
/// <param name="Total">Everything that left the source account: the amount paid plus all of the above.</param>
public sealed record PayoutCharges(Money Fee, Money DynamicFee, Money FeeTax, Money TransactionTax, Money Total)
{
    /// <summary>
    /// The tariff with its tax and the movement tax: what the payout cost besides the amount paid.
    /// </summary>
    /// <returns>The sum, in minor units.</returns>
    public long ChargesAmount() => Fee.Amount + DynamicFee.Amount + FeeTax.Amount + TransactionTax.Amount;
}
