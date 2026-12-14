using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

/// <summary>
/// The collection account of a tenant: its merchant at the payment provider. It never carries a secret: of each one
/// only its last four characters, so the tenant can tell which keys are connected; a <c>null</c> hint means the secret
/// is not configured.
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
    /// The payment provider that serves the country of the tenant. <c>null</c> when none serves it.
    /// </summary>
    /// <example>Wompi</example>
    public string? Provider { get; set; }

    /// <summary>
    /// Where the connection stands.
    /// </summary>
    public MerchantAccountStatus Status { get; set; }

    /// <summary>
    /// The environment of the provider the connected keys belong to: <c>Sandbox</c> (1) for test keys, <c>Production</c> (2)
    /// for live keys. Each account has its own (pendings/660). <c>null</c> while no keys are connected.
    /// </summary>
    public MerchantAccountEnvironment? Environment { get; set; }

    /// <summary>
    /// The public key of the merchant.
    /// </summary>
    /// <example>pub_prod_Kx7aB2c9dE4fG6hJ8kL0mN3pQ5rS7tUv</example>
    public string? PublicKey { get; set; }

    /// <summary>
    /// The name the provider has for the merchant.
    /// </summary>
    /// <example>CONJUNTO RESIDENCIAL LOS ALMENDROS PH</example>
    public string? MerchantName { get; set; }

    /// <summary>
    /// The last four characters of the private key.
    /// </summary>
    /// <example>Z9xC</example>
    public string? PrivateKeyHint { get; set; }

    /// <summary>
    /// The last four characters of the events secret.
    /// </summary>
    /// <example>s6A8</example>
    public string? EventsSecretHint { get; set; }

    /// <summary>
    /// The last four characters of the integrity secret.
    /// </summary>
    /// <example>g5H7</example>
    public string? IntegritySecretHint { get; set; }

    /// <summary>
    /// Whether the account can pay out to third parties.
    /// </summary>
    /// <example>false</example>
    public bool PayoutsEnabled { get; set; }

    /// <summary>
    /// The account at the provider the payouts are paid from.
    /// </summary>
    /// <example>110455</example>
    public string? PayoutsSourceAccountId { get; set; }

    /// <summary>
    /// The last four characters of the key of the payouts API.
    /// </summary>
    /// <example>s4A6</example>
    public string? PayoutsApiKeyHint { get; set; }

    /// <summary>
    /// When the keys were last checked with the provider.
    /// </summary>
    public Instant? LastValidatedAt { get; set; }

    /// <summary>
    /// While the account is <c>Invalid</c>, the code of the error that says why the provider stopped accepting the keys.
    /// </summary>
    /// <example>344</example>
    public string? InvalidReasonCode { get; set; }

    /// <summary>
    /// The same reason, in the language of the request.
    /// </summary>
    /// <example>The payment gateway rejected the keys: check that you copied them complete and from the right merchant.</example>
    public string? InvalidReasonMessage { get; set; }

    /// <summary>
    /// The webhook URL to configure on the provider's panel; the same for every tenant.
    /// </summary>
    /// <example>https://www.kappali.com/svc/ms-payments/api/Payment/notify/wompi</example>
    public string? EventsUrl { get; set; }

    /// <summary>
    /// The rates the provider charges the tenant: its own if it set them, the provider's default otherwise. Rates in basis
    /// points and the fixed amount in minor units.
    /// </summary>
    public ProviderFeeScheduleDto? FeeSchedule { get; set; }

    /// <summary>
    /// Whether the rates are the provider's default because the tenant has not set its own.
    /// </summary>
    /// <example>true</example>
    public bool FeeScheduleIsDefault { get; set; }

    /// <summary>
    /// The smallest payment that is collected online, one per currency in minor units: the provider's, raised by the
    /// tenant's minimum where it is higher; empty when there is none. A smaller amount has to be collected another way.
    /// </summary>
    public List<Money> MinimumAmounts { get; set; } = [];

    /// <summary>
    /// The minimum the tenant set, in minor units. <c>null</c> when it has none.
    /// </summary>
    public Money? MinimumAmount { get; set; }

    /// <summary>
    /// The provider's own minimum, one per currency in minor units: the floor the tenant cannot go below.
    /// </summary>
    public List<Money> ProviderMinimumAmounts { get; set; } = [];

    /// <summary>
    /// Builds the view of an account.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="options">The deployment's providers: the webhook URL and the default rates.</param>
    /// <returns>The view, without secrets.</returns>
    public static MerchantAccountDto From(MerchantAccountAggregate account, PaymentProvidersOptions options) => new()
    {
        FeeSchedule = ProviderFeeScheduleDto.From(account.FeeSchedule ?? options.DefaultFeeFor(account.Provider)),
        FeeScheduleIsDefault = account.FeeSchedule is null,
        MinimumAmounts = options.EffectiveMinimumAmountsOf(account.Provider, account.MinimumAmount),
        MinimumAmount = account.MinimumAmount,
        ProviderMinimumAmounts = options.MinimumAmountsOf(account.Provider),
        Id = account.Id,
        Tenant = account.Tenant,
        Provider = account.Provider,
        Status = account.Status,
        Environment = options.EnvironmentOf(account),
        PublicKey = account.PublicKey,
        MerchantName = account.MerchantName,
        PrivateKeyHint = account.PrivateKeyHint,
        EventsSecretHint = account.EventsSecretHint,
        IntegritySecretHint = account.IntegritySecretHint,
        PayoutsEnabled = account.PayoutsEnabled,
        PayoutsSourceAccountId = account.PayoutsSourceAccountId,
        PayoutsApiKeyHint = account.PayoutsApiKeyHint,
        LastValidatedAt = account.LastValidatedAt,
        InvalidReasonCode = account.InvalidReasonCode,
        InvalidReasonMessage = account.InvalidReasonCode is null ? null : new Error(account.InvalidReasonCode).GetMessage(),
        EventsUrl = options.EventsUrl.ToString()
    };

    /// <summary>
    /// The view of a tenant that has no account yet: it is waiting for its keys.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="provider">Provider routed for the tenant's country, when known.</param>
    /// <param name="options">The deployment's providers: the webhook URL and the default rates.</param>
    /// <returns>A pending account.</returns>
    public static MerchantAccountDto Pending(Guid tenant, string? provider, PaymentProvidersOptions options) => new()
    {
        FeeSchedule = ProviderFeeScheduleDto.From(options.DefaultFeeFor(provider)),
        FeeScheduleIsDefault = true,
        MinimumAmounts = options.MinimumAmountsOf(provider),
        ProviderMinimumAmounts = options.MinimumAmountsOf(provider),
        Id = MerchantAccountAggregate.IdFor(tenant),
        Tenant = tenant,
        Provider = provider,
        Status = MerchantAccountStatus.PendingConnection,
        EventsUrl = options.EventsUrl.ToString()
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
