using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain;

/// <summary>
/// A gateway in the catalog of a country and a currency: whether the tenants of that country can connect it, what it
/// charges them and the smallest amounts it accepts (pendings/660 block 1, pendings/792).
/// </summary>
/// <remarks>
/// They are the gateway's published terms, administered by the platform and not written in the configuration: a
/// collection account starts from them and its tenant can adjust them, never the minimum below the gateway's. The gateway,
/// the country and the currency are its key and do not change; another currency is another entry.
/// <para>
/// Every amount is in minor units of <see cref="Currency"/> and every rate in basis points (rules 04 and 05).
/// </para>
/// </remarks>
public class PaymentGatewayCountryAggregate(Guid id) : AggregateRootBase(id)
{
    /// <summary>
    /// Namespace of the ids derived from the key. Changing it would duplicate every seeded entry.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("c4a9d7e2-5b13-4f86-a0e9-7d2c6b81f354");

    /// <summary>
    /// Code of the gateway, the one its adapter declares (for example <c>Wompi</c>).
    /// </summary>
    public string Gateway { get; private set; } = null!;

    /// <summary>
    /// ISO 3166-1 alpha-2 country the entry offers the gateway in.
    /// </summary>
    public string Country { get; private set; } = null!;

    /// <summary>
    /// ISO 4217 currency of the amounts of the entry.
    /// </summary>
    public string Currency { get; private set; } = null!;

    /// <summary>
    /// Whether the tenants of the country can connect the gateway.
    /// </summary>
    public bool IsOffered { get; private set; }

    /// <summary>
    /// What the gateway charges for each collected payment.
    /// </summary>
    public ProviderFeeSchedule CollectFees { get; private set; } = null!;

    /// <summary>
    /// What the gateway charges for each payout; null when it does not pay third parties in the country.
    /// </summary>
    public ProviderFeeRate? PayoutFee { get; private set; }

    /// <summary>
    /// The smallest payment the gateway accepts.
    /// </summary>
    public Money MinimumCollectAmount { get; private set; } = null!;

    /// <summary>
    /// The smallest payout the gateway accepts; null when it does not pay third parties in the country.
    /// </summary>
    public Money? MinimumPayoutAmount { get; private set; }

    /// <summary>
    /// Where the gateway explains how to open the merchant and get the credentials.
    /// </summary>
    public string? InstructionsUrl { get; private set; }

    /// <summary>
    /// The tax on the financial movement the gateway withholds on each payout, in basis points; null when there is none.
    /// </summary>
    /// <remarks>Loose member (rule 31): the entries stored before it read as null and the seed completes them.</remarks>
    public int? PayoutTransactionTaxBasisPoints { get; private set; }

    /// <summary>
    /// Estimates the tax on the financial movement of a payout that takes <paramref name="debited"/> out of the account.
    /// </summary>
    /// <param name="debited">What leaves the account before the tax.</param>
    /// <returns>The estimate, zero when there is no such tax.</returns>
    public Money EstimateTransactionTax(Money debited)
    {
        ArgumentNullException.ThrowIfNull(debited);

        var basisPoints = PayoutTransactionTaxBasisPoints ?? 0;

        return Money.FromLong((long)Math.Round(debited.Amount * (decimal)basisPoints / 10_000m, MidpointRounding.AwayFromZero), debited.Currency);
    }

    /// <summary>
    /// Completes, from the seed, what an entry stored before a field existed does not have. Never overwrites what is set.
    /// </summary>
    /// <param name="seeded">The terms of the seed.</param>
    /// <returns><see langword="true"/> when something was completed.</returns>
    public bool CompleteFrom(PaymentGatewayCountryTerms seeded)
    {
        ArgumentNullException.ThrowIfNull(seeded);

        if (PayoutTransactionTaxBasisPoints is not null || seeded.PayoutTransactionTaxBasisPoints is null || PayoutFee is null)
        {
            return false;
        }

        PayoutTransactionTaxBasisPoints = seeded.PayoutTransactionTaxBasisPoints;
        UpdatedBy = CodeDesignPlus.Net.Core.Abstractions.Users.SystemUser.Id;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        return true;
    }

    /// <summary>
    /// The id of the entry of a gateway in a country and a currency: always the same for the same key, so the seed finds
    /// what it already created.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="currency">ISO 4217 currency.</param>
    /// <returns>The deterministic id.</returns>
    public static Guid IdFor(string gateway, string country, string currency) => DeterministicGuid.Create(IdNamespace, $"{gateway.Trim().ToUpperInvariant()}|{country.Trim().ToUpperInvariant()}|{currency.Trim().ToUpperInvariant()}");

    /// <summary>
    /// Adds a gateway to the catalog of a country.
    /// </summary>
    /// <param name="id">The id of the entry.</param>
    /// <param name="gateway">Code of the gateway.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="currency">ISO 4217 currency of its amounts.</param>
    /// <param name="terms">What the gateway publishes there.</param>
    /// <param name="createdBy">Who added it.</param>
    /// <returns>The entry.</returns>
    public static PaymentGatewayCountryAggregate Create(Guid id, string gateway, string country, string currency, PaymentGatewayCountryTerms terms, Guid createdBy)
    {
        DomainGuard.GuidIsEmpty(id, Errors.PaymentGatewayCountryIdCannotBeEmpty);
        DomainGuard.IsNullOrEmpty(gateway, Errors.PaymentProviderIsRequired);
        DomainGuard.IsNullOrEmpty(country, Errors.CountryCannotBeNullOrEmpty);
        DomainGuard.IsTrue(country.Trim().Length != 2, Errors.CountryCannotBeGreaterThan2Characters);
        DomainGuard.IsNullOrEmpty(currency, Errors.CurrencyIsRequired);

        var normalizedCurrency = currency.Trim().ToUpperInvariant();

        Validate(normalizedCurrency, terms);

        var aggregate = new PaymentGatewayCountryAggregate(id)
        {
            Gateway = gateway.Trim(),
            Country = country.Trim().ToUpperInvariant(),
            Currency = normalizedCurrency,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        aggregate.Apply(terms);

        aggregate.AddEvent(PaymentGatewayCountryCreatedDomainEvent.Create(id, aggregate.Gateway, aggregate.Country, aggregate.Currency, aggregate.IsOffered));

        return aggregate;
    }

    /// <summary>
    /// Changes what the gateway publishes in the country, when it raises its rates or its minimums. The collection accounts
    /// that did not set their own follow it from the next payment.
    /// </summary>
    /// <param name="terms">The new terms.</param>
    /// <param name="updatedBy">Who changed them.</param>
    public void Update(PaymentGatewayCountryTerms terms, Guid updatedBy)
    {
        Validate(Currency, terms);

        Apply(terms);

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(PaymentGatewayCountryUpdatedDomainEvent.Create(Id, Gateway, Country, Currency, IsOffered));
    }

    /// <summary>
    /// Removes the gateway from the catalog of the country.
    /// </summary>
    /// <param name="deletedBy">Who removed it.</param>
    public void Delete(Guid deletedBy)
    {
        var now = SystemClock.Instance.GetCurrentInstant();

        IsActive = false;
        IsDeleted = true;
        DeletedBy = deletedBy;
        DeletedAt = now;
        UpdatedBy = deletedBy;
        UpdatedAt = now;

        AddEvent(PaymentGatewayCountryDeletedDomainEvent.Create(Id, Gateway, Country, Currency));
    }

    private void Apply(PaymentGatewayCountryTerms terms)
    {
        IsOffered = terms.IsOffered;
        CollectFees = terms.CollectFees;
        PayoutFee = terms.PayoutFee;
        MinimumCollectAmount = terms.MinimumCollectAmount;
        MinimumPayoutAmount = terms.MinimumPayoutAmount;
        InstructionsUrl = string.IsNullOrWhiteSpace(terms.InstructionsUrl) ? null : terms.InstructionsUrl.Trim();
        PayoutTransactionTaxBasisPoints = terms.PayoutFee is null ? null : terms.PayoutTransactionTaxBasisPoints;
    }

    private static void Validate(string currency, PaymentGatewayCountryTerms terms)
    {
        DomainGuard.IsNull(terms, Errors.ProviderFeeScheduleIsRequired);
        DomainGuard.IsNull(terms.CollectFees, Errors.ProviderFeeScheduleIsRequired);
        DomainGuard.IsNull(terms.MinimumCollectAmount, Errors.PaymentGatewayCountryMinimumMustBePositive);
        DomainGuard.IsTrue(terms.MinimumCollectAmount.Amount <= 0 || terms.MinimumPayoutAmount is { Amount: <= 0 }, Errors.PaymentGatewayCountryMinimumMustBePositive);

        var amounts = new List<Money> { terms.MinimumCollectAmount, terms.CollectFees.Default.FixedAmount };

        amounts.AddRange((terms.CollectFees.ByPaymentMethod ?? []).Select(x => x.Rate.FixedAmount));

        if (terms.PayoutFee is not null)
        {
            amounts.Add(terms.PayoutFee.FixedAmount);
        }

        if (terms.MinimumPayoutAmount is not null)
        {
            amounts.Add(terms.MinimumPayoutAmount);
        }

        DomainGuard.IsTrue(amounts.Exists(x => !string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase)), Errors.PaymentGatewayCountryAmountsMustBeInItsCurrency);

        var validUrl = string.IsNullOrWhiteSpace(terms.InstructionsUrl) || (Uri.TryCreate(terms.InstructionsUrl.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps);

        DomainGuard.IsFalse(validUrl, Errors.PaymentGatewayCountryInstructionsUrlIsInvalid);
        DomainGuard.IsTrue(terms.PayoutTransactionTaxBasisPoints is < 0 or > 10_000, Errors.PaymentGatewayCountryTransactionTaxIsInvalid);
    }
}
