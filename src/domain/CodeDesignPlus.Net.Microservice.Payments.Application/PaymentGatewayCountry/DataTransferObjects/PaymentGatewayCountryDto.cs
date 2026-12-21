using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.DataTransferObjects;

/// <summary>
/// A gateway in the catalog of a country and a currency: whether it is offered, what it charges and its minimums. Rates in
/// basis points and amounts in minor units.
/// </summary>
public class PaymentGatewayCountryDto
{
    /// <summary>
    /// The identifier of the entry.
    /// </summary>
    /// <example>3f8b2c1d-6e4a-5b79-8c0d-1e2f3a4b5c6d</example>
    public Guid Id { get; set; }

    /// <summary>
    /// The code of the gateway.
    /// </summary>
    /// <example>Wompi</example>
    public string Gateway { get; set; } = null!;

    /// <summary>
    /// The country, as an ISO 3166-1 alpha-2 code.
    /// </summary>
    /// <example>CO</example>
    public string Country { get; set; } = null!;

    /// <summary>
    /// The currency of its amounts, as an ISO 4217 code.
    /// </summary>
    /// <example>COP</example>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// Whether the tenants of the country can connect it.
    /// </summary>
    /// <example>true</example>
    public bool IsOffered { get; set; }

    /// <summary>
    /// What it charges for each collected payment, by payment method when it differs.
    /// </summary>
    public ProviderFeeScheduleDto CollectFees { get; set; } = null!;

    /// <summary>
    /// What it charges for each payout. <c>null</c> when it does not pay third parties in the country.
    /// </summary>
    public ProviderFeeRateDto? PayoutFee { get; set; }

    /// <summary>
    /// The smallest payment it accepts, in minor units.
    /// </summary>
    public Money MinimumCollectAmount { get; set; } = null!;

    /// <summary>
    /// The smallest payout it accepts, in minor units. <c>null</c> when it does not pay third parties in the country.
    /// </summary>
    public Money? MinimumPayoutAmount { get; set; }

    /// <summary>
    /// The tax on the financial movement the gateway withholds on each payout, as a percentage; null when there is none.
    /// </summary>
    /// <example>0.4</example>
    public decimal? PayoutTransactionTaxPercentage { get; set; }

    /// <summary>
    /// Where the gateway explains how to open the merchant and get the credentials.
    /// </summary>
    /// <example>https://docs.wompi.co/docs/colombia/inicio-rapido/</example>
    public string? InstructionsUrl { get; set; }

    /// <summary>
    /// When it was added.
    /// </summary>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// When it last changed.
    /// </summary>
    public Instant? UpdatedAt { get; set; }

    /// <summary>
    /// The view of an entry.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The view.</returns>
    public static PaymentGatewayCountryDto From(PaymentGatewayCountryAggregate entry) => new()
    {
        Id = entry.Id,
        Gateway = entry.Gateway,
        Country = entry.Country,
        Currency = entry.Currency,
        IsOffered = entry.IsOffered,
        CollectFees = ProviderFeeScheduleDto.From(entry.CollectFees)!,
        PayoutFee = entry.PayoutFee is null ? null : ProviderFeeRateDto.From(entry.PayoutFee),
        MinimumCollectAmount = entry.MinimumCollectAmount,
        MinimumPayoutAmount = entry.MinimumPayoutAmount,
        PayoutTransactionTaxPercentage = entry.PayoutTransactionTaxBasisPoints is { } basisPoints ? basisPoints / 100m : null,
        InstructionsUrl = entry.InstructionsUrl,
        CreatedAt = entry.CreatedAt,
        UpdatedAt = entry.UpdatedAt
    };
}

/// <summary>
/// A gateway the tenant in session can connect: what the adapter declares and what it publishes in the tenant's country.
/// </summary>
public class PaymentGatewayOfferDto
{
    /// <summary>
    /// The gateway: what it can do and the credentials it asks for.
    /// </summary>
    public PaymentGateway.DataTransferObjects.PaymentGatewayDto Gateway { get; set; } = null!;

    /// <summary>
    /// What it publishes in the tenant's country: rates, minimums and instructions.
    /// </summary>
    public PaymentGatewayCountryDto Terms { get; set; } = null!;
}
