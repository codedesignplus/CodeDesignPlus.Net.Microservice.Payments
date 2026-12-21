using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

/// <summary>
/// The collection account of a tenant: its merchant at the payment gateway it chose. It never carries a secret: of each
/// secret credential only its last four characters, so the tenant can tell which ones are connected.
/// </summary>
public class MerchantAccountDto
{
    /// <summary>
    /// The identifier of the account; it derives from the tenant.
    /// </summary>
    /// <example>5f0c7a2e-3b1d-5e4f-8a6c-9d2b4e6f8a1c</example>
    public Guid Id { get; set; }

    /// <summary>
    /// The tenant that owns the account.
    /// </summary>
    /// <example>a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d</example>
    public Guid Tenant { get; set; }

    /// <summary>
    /// The country of the tenant, as an ISO 3166-1 alpha-2 code: the gateways offered to it are the ones of the catalog
    /// for that country.
    /// </summary>
    /// <example>CO</example>
    public string? Country { get; set; }

    /// <summary>
    /// The code of the gateway the account is connected to. <c>null</c> while it is not connected.
    /// </summary>
    /// <example>Wompi</example>
    public string? Provider { get; set; }

    /// <summary>
    /// What the gateway of the account can do; empty while it is not connected.
    /// </summary>
    public List<PaymentGatewayCapability> Capabilities { get; set; } = [];

    /// <summary>
    /// Where the connection stands.
    /// </summary>
    public MerchantAccountStatus Status { get; set; }

    /// <summary>
    /// The environment of the gateway the connected credentials belong to: <c>Sandbox</c> (1) for test credentials,
    /// <c>Production</c> (2) for live ones. <c>null</c> while it is not connected.
    /// </summary>
    public MerchantAccountEnvironment? Environment { get; set; }

    /// <summary>
    /// The name the gateway has for the merchant.
    /// </summary>
    /// <example>CONJUNTO RESIDENCIAL LOS ALMENDROS PH</example>
    public string? MerchantName { get; set; }

    /// <summary>
    /// The connected credentials, collection and payouts, by the key the gateway declares: the value of the public ones and
    /// only the last four characters of the secret ones.
    /// </summary>
    public List<MerchantCredentialDto> Credentials { get; set; } = [];

    /// <summary>
    /// Whether the account can pay out to third parties.
    /// </summary>
    /// <example>false</example>
    public bool PayoutsEnabled { get; set; }

    /// <summary>
    /// The account at the gateway the payouts are paid from. <c>null</c> while payouts are not connected.
    /// </summary>
    public PayoutsSourceAccountDto? PayoutsSourceAccount { get; set; }

    /// <summary>
    /// When the credentials were last checked with the gateway.
    /// </summary>
    public Instant? LastValidatedAt { get; set; }

    /// <summary>
    /// While the account is <c>Invalid</c>, the code of the error that says why the gateway stopped accepting the keys.
    /// </summary>
    /// <example>344</example>
    public string? InvalidReasonCode { get; set; }

    /// <summary>
    /// The same reason, in the language of the request.
    /// </summary>
    /// <example>The payment gateway rejected the keys: check that you copied them complete and from the right merchant.</example>
    public string? InvalidReasonMessage { get; set; }

    /// <summary>
    /// The URL to configure on the gateway's panel for the collection events; the same for every tenant of the gateway.
    /// <c>null</c> while it is not connected.
    /// </summary>
    /// <example>https://www.kappali.com/svc/ms-payments/api/Payment/notify/wompi</example>
    public string? EventsUrl { get; set; }

    /// <summary>
    /// The URL to configure on the gateway's panel for the payouts events, apart from the collection one. <c>null</c> when
    /// the gateway does not pay third parties.
    /// </summary>
    /// <example>https://www.kappali.com/svc/ms-payments/api/Payment/notify/wompi/payouts</example>
    public string? PayoutsEventsUrl { get; set; }

    /// <summary>
    /// The rates the gateway charges the tenant for each collected payment: its own if it set them, the ones of the catalog
    /// of gateways for its country otherwise. Rates in basis points and the fixed amount in minor units.
    /// </summary>
    public ProviderFeeScheduleDto? FeeSchedule { get; set; }

    /// <summary>
    /// Whether the rates are the ones of the catalog because the tenant has not set its own.
    /// </summary>
    /// <example>true</example>
    public bool FeeScheduleIsDefault { get; set; }

    /// <summary>
    /// The smallest payment that is collected online, one per currency in minor units: the gateway's, raised by the
    /// tenant's minimum where it is higher; empty when there is none. A smaller amount has to be collected another way.
    /// </summary>
    public List<Money> MinimumAmounts { get; set; } = [];

    /// <summary>
    /// The minimum the tenant set, in minor units. <c>null</c> when it has none.
    /// </summary>
    public Money? MinimumAmount { get; set; }

    /// <summary>
    /// The gateway's own minimum from the catalog, one per currency in minor units: the floor the tenant cannot go below.
    /// </summary>
    public List<Money> ProviderMinimumAmounts { get; set; } = [];

    /// <summary>
    /// What the gateway charges for each payout, from the catalog, one per currency; empty when it does not pay third
    /// parties.
    /// </summary>
    public List<ProviderFeeRateDto> PayoutFees { get; set; } = [];

    /// <summary>
    /// The smallest payout the gateway accepts, from the catalog, one per currency in minor units.
    /// </summary>
    public List<Money> PayoutMinimumAmounts { get; set; } = [];

    /// <summary>
    /// Builds the view of an account.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="catalog">The entries of the catalog of its gateway in its country, one per currency.</param>
    /// <param name="capabilities">What its gateway can do.</param>
    /// <param name="eventsUrl">The URL of the collection events of its gateway.</param>
    /// <param name="payoutsEventsUrl">The URL of the payouts events of its gateway, when it pays third parties.</param>
    /// <returns>The view, without secrets.</returns>
    public static MerchantAccountDto From(MerchantAccountAggregate account, IReadOnlyList<PaymentGatewayCountryAggregate> catalog, IReadOnlyList<PaymentGatewayCapability> capabilities, string? eventsUrl, string? payoutsEventsUrl)
    {
        ArgumentNullException.ThrowIfNull(account);

        var entries = catalog ?? [];
        var gatewayMinimums = entries.Select(x => x.MinimumCollectAmount).ToList();
        var currencies = gatewayMinimums.Select(x => x.Currency).ToList();

        if (account.MinimumAmount is not null && !currencies.Contains(account.MinimumAmount.Currency, StringComparer.OrdinalIgnoreCase))
        {
            currencies.Add(account.MinimumAmount.Currency);
        }

        return new MerchantAccountDto
        {
            Id = account.Id,
            Tenant = account.Tenant,
            Country = account.Country,
            Provider = account.Provider,
            Capabilities = [.. capabilities ?? []],
            Status = account.Status,
            Environment = account.Environment,
            MerchantName = account.MerchantName,
            Credentials = [.. MerchantCredentialDto.From(account.CollectCredentials, GatewayCredentialGroup.Collect), .. MerchantCredentialDto.From(account.PayoutsCredentials, GatewayCredentialGroup.Payouts)],
            PayoutsEnabled = account.PayoutsEnabled,
            PayoutsSourceAccount = PayoutsSourceAccountDto.From(account.PayoutsSourceAccount),
            LastValidatedAt = account.LastValidatedAt,
            InvalidReasonCode = account.InvalidReasonCode,
            InvalidReasonMessage = account.InvalidReasonCode is null ? null : new Error(account.InvalidReasonCode).GetMessage(),
            EventsUrl = eventsUrl,
            PayoutsEventsUrl = payoutsEventsUrl,
            FeeSchedule = ProviderFeeScheduleDto.From(account.FeeSchedule ?? entries.FirstOrDefault()?.CollectFees),
            FeeScheduleIsDefault = account.FeeSchedule is null,
            MinimumAmounts = [.. currencies.Select(currency => Common.Gateways.PaymentGatewayTerms.EffectiveMinimum(gatewayMinimums.Find(x => string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase)), account.MinimumAmount, currency)!)],
            MinimumAmount = account.MinimumAmount,
            ProviderMinimumAmounts = gatewayMinimums,
            PayoutFees = [.. entries.Where(x => x.PayoutFee is not null).Select(x => ProviderFeeRateDto.From(x.PayoutFee!))],
            PayoutMinimumAmounts = [.. entries.Where(x => x.MinimumPayoutAmount is not null).Select(x => x.MinimumPayoutAmount!)]
        };
    }

    /// <summary>
    /// The view of a tenant that has no account yet: it is waiting for its gateway and its credentials.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="country">The country of the tenant, when known.</param>
    /// <returns>A pending account.</returns>
    public static MerchantAccountDto Pending(Guid tenant, string? country) => new()
    {
        Id = MerchantAccountAggregate.IdFor(tenant),
        Tenant = tenant,
        Country = country,
        Status = MerchantAccountStatus.PendingConnection,
        FeeScheduleIsDefault = true
    };
}

/// <summary>
/// A connected credential, without its secret.
/// </summary>
public class MerchantCredentialDto
{
    /// <summary>
    /// The key the gateway declares for the credential.
    /// </summary>
    /// <example>publicKey</example>
    public string Key { get; set; } = null!;

    /// <summary>
    /// The group it belongs to: <c>Collect</c> (1) or <c>Payouts</c> (2).
    /// </summary>
    public GatewayCredentialGroup Group { get; set; }

    /// <summary>
    /// Whether it is a secret: then only <c>hint</c> comes, never the value.
    /// </summary>
    /// <example>false</example>
    public bool IsSecret { get; set; }

    /// <summary>
    /// The value of a credential that is not secret, such as a public key. <c>null</c> for a secret.
    /// </summary>
    /// <example>pub_prod_Kx7aB2c9dE4fG6hJ8kL0mN3pQ5rS7tUv</example>
    public string? Value { get; set; }

    /// <summary>
    /// The last four characters of a secret. <c>null</c> for a credential that is not secret.
    /// </summary>
    /// <example>Z9xC</example>
    public string? Hint { get; set; }

    /// <summary>
    /// The views of a group of stored credentials.
    /// </summary>
    /// <param name="credentials">The stored credentials, or null.</param>
    /// <param name="group">Their group.</param>
    /// <returns>One view per credential.</returns>
    public static IEnumerable<MerchantCredentialDto> From(StoredCredentials? credentials, GatewayCredentialGroup group)
    {
        if (credentials is null)
        {
            return [];
        }

        var clear = (credentials.Values ?? []).Select(x => new MerchantCredentialDto { Key = x.Key, Group = group, IsSecret = false, Value = x.Value });
        var secret = (credentials.Sealed ?? []).Keys.Select(key => new MerchantCredentialDto { Key = key, Group = group, IsSecret = true, Hint = (credentials.Hints ?? []).GetValueOrDefault(key) });

        return [.. clear, .. secret];
    }
}

/// <summary>
/// The account at the gateway the payouts are paid from.
/// </summary>
public class PayoutsSourceAccountDto
{
    /// <summary>
    /// The id of the account at the gateway.
    /// </summary>
    /// <example>WOMPI_ACCOUNT</example>
    public string Id { get; set; } = null!;

    /// <summary>
    /// Whether it is the gateway's own balance or a bank account.
    /// </summary>
    /// <example>BankAccount</example>
    public PayoutsSourceAccountKind Kind { get; set; }

    /// <summary>
    /// The type of the bank account, as the gateway names it; none for the gateway's own balance.
    /// </summary>
    /// <example>AHORROS</example>
    public string? AccountType { get; set; }

    /// <summary>
    /// The bank of the account, when it is a bank account.
    /// </summary>
    /// <example>Bancolombia</example>
    public string? BankName { get; set; }

    /// <summary>
    /// The last four characters of the number behind a mask; never the whole number.
    /// </summary>
    /// <example>•••• 7890</example>
    public string? MaskedNumber { get; set; }

    /// <summary>
    /// The view of a source account.
    /// </summary>
    /// <param name="source">The source account, or null.</param>
    /// <returns>The view, or null.</returns>
    public static PayoutsSourceAccountDto? From(PayoutsSourceAccount? source) => source is null ? null : new()
    {
        Id = source.Id,
        Kind = source.Kind,
        AccountType = source.AccountType,
        BankName = source.BankName,
        MaskedNumber = PayoutsSourceAccount.MaskNumber(source.MaskedNumber)
    };
}

/// <summary>
/// The rates a provider charges: a default rate and, optionally, one per payment method.
/// </summary>
public class ProviderFeeScheduleDto
{
    /// <summary>
    /// The rate of every payment method without a rate of its own.
    /// </summary>
    public ProviderFeeRateDto Default { get; set; } = null!;

    /// <summary>
    /// The payment methods with a rate of their own.
    /// </summary>
    public List<PaymentMethodFeeRateDto> ByPaymentMethod { get; set; } = [];

    /// <summary>
    /// The view of a schedule.
    /// </summary>
    /// <param name="schedule">The schedule, or null.</param>
    /// <returns>The view, or null when there is no schedule.</returns>
    public static ProviderFeeScheduleDto? From(ProviderFeeSchedule? schedule) => schedule is null ? null : new()
    {
        Default = ProviderFeeRateDto.From(schedule.Default),
        ByPaymentMethod = [.. (schedule.ByPaymentMethod ?? []).Select(x => new PaymentMethodFeeRateDto { PaymentMethodType = x.PaymentMethodType, Rate = ProviderFeeRateDto.From(x.Rate) })]
    };
}

/// <summary>
/// A rate of a provider: a percentage of the payment plus a fixed amount, and the tax on the commission.
/// </summary>
public class ProviderFeeRateDto
{
    /// <summary>
    /// The percentage of the payment, in basis points (<c>265</c> is 2.65 %).
    /// </summary>
    /// <example>265</example>
    public int RateBasisPoints { get; set; }

    /// <summary>
    /// The fixed amount per payment, in minor units of <c>currency</c> (<c>70000</c> is 700.00 COP).
    /// </summary>
    /// <example>70000</example>
    public long FixedAmount { get; set; }

    /// <summary>
    /// The currency of the fixed amount, as an ISO 4217 code.
    /// </summary>
    /// <example>COP</example>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// The tax on the commission, in basis points (<c>1900</c> is 19 %).
    /// </summary>
    /// <example>1900</example>
    public int TaxRateBasisPoints { get; set; }

    /// <summary>
    /// The view of a rate.
    /// </summary>
    /// <param name="rate">The rate.</param>
    /// <returns>The view.</returns>
    public static ProviderFeeRateDto From(ProviderFeeRate rate) => new()
    {
        RateBasisPoints = rate.RateBasisPoints,
        FixedAmount = rate.FixedAmount.Amount,
        Currency = rate.FixedAmount.Currency,
        TaxRateBasisPoints = rate.TaxRateBasisPoints
    };
}

/// <summary>
/// The rate of one payment method.
/// </summary>
public class PaymentMethodFeeRateDto
{
    /// <summary>
    /// The payment method as the provider names it.
    /// </summary>
    /// <example>NEQUI</example>
    public string PaymentMethodType { get; set; } = null!;

    /// <summary>
    /// The rate of the payment method.
    /// </summary>
    public ProviderFeeRateDto Rate { get; set; } = null!;
}
