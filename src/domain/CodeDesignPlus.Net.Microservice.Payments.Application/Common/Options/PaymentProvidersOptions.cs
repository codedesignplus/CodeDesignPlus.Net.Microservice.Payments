using System.ComponentModel.DataAnnotations;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Common.Options;

/// <summary>
/// How this deployment chooses and uses the payment providers.
/// </summary>
public class PaymentProvidersOptions : IValidatableObject
{
    /// <summary>
    /// Name of the section in the configuration.
    /// </summary>
    public static readonly string Section = "PaymentProviders";

    /// <summary>
    /// Provider code by ISO 3166-1 alpha-2 country (for example <c>CO = Wompi</c>). A country without an entry has
    /// no online payments.
    /// </summary>
    public Dictionary<string, string> Routing { get; set; } = [];

    /// <summary>
    /// Environment of a collection account stored before each account kept its own. It restricts nothing: a tenant
    /// connects test or live keys in any deployment and its account takes the environment of its keys (pendings/660).
    /// </summary>
    public MerchantAccountEnvironment Environment { get; set; } = MerchantAccountEnvironment.Sandbox;

    /// <summary>
    /// The environment of a collection account: the one it stored with its keys or, for an account stored without it,
    /// <see cref="Environment"/>.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The environment, or null while the account has no keys.</returns>
    public MerchantAccountEnvironment? EnvironmentOf(MerchantAccountAggregate account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (account.Environment is { } environment)
        {
            return environment;
        }

        return string.IsNullOrEmpty(account.PublicKey) ? null : Environment;
    }

    /// <summary>
    /// Page the provider returns to when the caller of a payment does not send one.
    /// </summary>
    [Required]
    public Uri DefaultReturnUrl { get; set; } = null!;

    /// <summary>
    /// The webhook URL every merchant must configure on its provider panel. Shown to the tenant when it connects.
    /// </summary>
    [Required]
    public Uri EventsUrl { get; set; } = null!;

    /// <summary>
    /// How long the provider's hosted page accepts a payment after it is created.
    /// </summary>
    public TimeSpan CheckoutLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Cuánto se espera, después de que vence la página de pago, para cerrar como vencido un cobro sin transacción en el
    /// proveedor: una transacción iniciada en los últimos segundos de la página alcanza a aparecer (pendings/622). Cinco
    /// minutos por recomendación del experto en Wompi: su documentación no dice si el checkout crea la transacción desde que
    /// el pagador elige el medio, ni si el vencimiento lo valida el servidor, y el cierre es irreversible.
    /// </summary>
    public TimeSpan CheckoutExpirationGrace { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How old a payment in progress must be before the reconciliation asks the provider about it, so the payer still
    /// on the hosted page is not polled.
    /// </summary>
    public TimeSpan ReconciliationMinimumAge { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Transit key that encrypts the secrets of every tenant's collection account. It is derived by context: the
    /// tenant in the context keeps one tenant's ciphertext from decrypting as another's.
    /// </summary>
    [Required]
    public string SecretsKeyName { get; set; } = null!;

    /// <summary>
    /// How long the decrypted secrets of an account stay in this process's memory. Short on purpose: it only absorbs
    /// the peaks, and a rotated key in another process is noticed through the version of the account anyway.
    /// </summary>
    public TimeSpan SecretsCacheLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How many rejections of the keys in a row invalidate a collection account. More than one, so a transient failure
    /// never stops a tenant from charging online.
    /// </summary>
    public int InvalidateAfterRejections { get; set; } = 3;

    /// <summary>
    /// How many payments the reconciliation asks about in a run.
    /// </summary>
    public int ReconciliationBatchSize { get; set; } = 200;

    /// <summary>
    /// How far back the settlement run looks for settlements the providers created (Kappali pendings/755). A settlement can
    /// stay in process for weeks before the provider pays it out (Wompi's 3942470 was created on 30-oct-2026 and paid on
    /// 11-dec, when the bank account was activated), and it is recorded only once paid: the window has to cover that wait.
    /// </summary>
    public TimeSpan SettlementLookback { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    /// The rates each provider charges by default, by provider code. A tenant that has not set its own rates on its
    /// collection account pays these; the platform's account always does.
    /// </summary>
    public Dictionary<string, ProviderFeeScheduleOptions> DefaultFees { get; set; } = [];

    /// <summary>
    /// The smallest payment each provider accepts, by provider code and then by ISO 4217 currency, in minor units
    /// (for example <c>Wompi:COP = 150000</c>, $1.500). A provider or a currency without an entry has no minimum here.
    /// </summary>
    /// <remarks>
    /// Wompi's hosted page refuses a smaller amount before it creates any transaction («El monto mínimo de una transacción es
    /// $1,500 exceptuando impuestos»), so the payment would wait for an answer that never comes (pendings/665). Wompi
    /// excepts the taxes declared to it, and the hosted page receives none (only <c>amount-in-cents</c>): what it compares is
    /// the total. The value is Wompi's and can change, so it is configuration and not a constant.
    /// </remarks>
    public Dictionary<string, Dictionary<string, long>> MinimumAmounts { get; set; } = [];

    /// <summary>
    /// The smallest payment a provider accepts in a currency.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <param name="currency">ISO 4217 currency of the payment.</param>
    /// <returns>The minimum, or null when the deployment sets none for that provider and currency.</returns>
    public Money? MinimumAmountFor(string? provider, string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        return MinimumAmountsOf(provider).FirstOrDefault(x => string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The smallest payment that is charged online: the larger of the provider's and the tenant's, in the same currency
    /// (pendings/660). A tenant can raise the provider's minimum, never lower it.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <param name="currency">ISO 4217 currency of the payment.</param>
    /// <param name="accountMinimum">The tenant's own minimum, or null when it has none or it is the platform's account.</param>
    /// <returns>The minimum, or null when neither sets one in that currency.</returns>
    public Money? EffectiveMinimumFor(string? provider, string? currency, Money? accountMinimum)
    {
        var providerMinimum = MinimumAmountFor(provider, currency);
        var own = accountMinimum is not null && string.Equals(accountMinimum.Currency, currency, StringComparison.OrdinalIgnoreCase) ? accountMinimum : null;

        if (providerMinimum is null || own is null)
        {
            return providerMinimum ?? own;
        }

        return own.Amount > providerMinimum.Amount ? own : providerMinimum;
    }

    /// <summary>
    /// Every minimum that applies to an account, one per currency: the provider's, raised by the tenant's where it is higher.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <param name="accountMinimum">The tenant's own minimum, or null.</param>
    /// <returns>The minimums; empty when neither sets one.</returns>
    public List<Money> EffectiveMinimumAmountsOf(string? provider, Money? accountMinimum)
    {
        var currencies = MinimumAmountsOf(provider).Select(x => x.Currency).ToList();

        if (accountMinimum is not null && !currencies.Contains(accountMinimum.Currency, StringComparer.OrdinalIgnoreCase))
        {
            currencies.Add(accountMinimum.Currency);
        }

        return [.. currencies.Select(currency => EffectiveMinimumFor(provider, currency, accountMinimum)!)];
    }

    /// <summary>
    /// Every minimum of a provider, one per currency.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The minimums; empty when the deployment sets none for that provider.</returns>
    public List<Money> MinimumAmountsOf(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return [];
        }

        var entry = MinimumAmounts.FirstOrDefault(x => string.Equals(x.Key, provider, StringComparison.OrdinalIgnoreCase));

        return entry.Value is null ? [] : [.. entry.Value.Select(x => Money.FromLong(x.Value, x.Key.ToUpperInvariant()))];
    }

    /// <summary>
    /// The default rates of a provider.
    /// </summary>
    /// <param name="provider">The provider code.</param>
    /// <returns>The rates, or null when the deployment has none for that provider.</returns>
    public ProviderFeeSchedule? DefaultFeeFor(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return null;
        }

        var entry = DefaultFees.FirstOrDefault(x => string.Equals(x.Key, provider, StringComparison.OrdinalIgnoreCase));

        return entry.Value?.ToSchedule();
    }

    /// <summary>
    /// The provider routed for a country.
    /// </summary>
    /// <param name="country">ISO 3166-1 alpha-2 code.</param>
    /// <returns>The provider code, or null when no provider serves the country.</returns>
    public string? ProviderFor(string? country)
    {
        if (string.IsNullOrWhiteSpace(country))
        {
            return null;
        }

        var route = Routing.FirstOrDefault(x => string.Equals(x.Key, country, StringComparison.OrdinalIgnoreCase));

        return string.IsNullOrWhiteSpace(route.Value) ? null : route.Value;
    }

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Environment))
        {
            yield return new ValidationResult("Environment must be Sandbox or Production.", [nameof(Environment)]);
        }

        if (CheckoutLifetime <= TimeSpan.Zero)
        {
            yield return new ValidationResult("CheckoutLifetime must be greater than zero.", [nameof(CheckoutLifetime)]);
        }

        if (CheckoutExpirationGrace < TimeSpan.Zero)
        {
            yield return new ValidationResult("CheckoutExpirationGrace cannot be negative.", [nameof(CheckoutExpirationGrace)]);
        }

        if (ReconciliationMinimumAge <= TimeSpan.Zero)
        {
            yield return new ValidationResult("ReconciliationMinimumAge must be greater than zero.", [nameof(ReconciliationMinimumAge)]);
        }

        if (SecretsCacheLifetime <= TimeSpan.Zero)
        {
            yield return new ValidationResult("SecretsCacheLifetime must be greater than zero.", [nameof(SecretsCacheLifetime)]);
        }

        if (InvalidateAfterRejections <= 0)
        {
            yield return new ValidationResult("InvalidateAfterRejections must be greater than zero.", [nameof(InvalidateAfterRejections)]);
        }

        if (ReconciliationBatchSize <= 0)
        {
            yield return new ValidationResult("ReconciliationBatchSize must be greater than zero.", [nameof(ReconciliationBatchSize)]);
        }

        foreach (var (provider, minimums) in MinimumAmounts)
        {
            foreach (var (currency, amount) in minimums ?? [])
            {
                if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3 || amount < 0)
                {
                    yield return new ValidationResult($"MinimumAmounts:{provider}:{currency} must be an ISO 4217 currency with a non-negative amount in minor units.", [nameof(MinimumAmounts)]);
                }
            }
        }

        foreach (var (provider, fee) in DefaultFees)
        {
            foreach (var problem in fee?.Problems() ?? ["the rates are missing"])
            {
                yield return new ValidationResult($"DefaultFees:{provider}: {problem}.", [nameof(DefaultFees)]);
            }
        }
    }
}

/// <summary>
/// The default rates of a provider, as they are written in the configuration.
/// </summary>
public class ProviderFeeScheduleOptions
{
    /// <summary>
    /// The rate of every payment method without its own.
    /// </summary>
    public ProviderFeeRateOptions Default { get; set; } = null!;

    /// <summary>
    /// The payment methods with a rate of their own, by the code the provider gives the method (for example <c>CARD</c>).
    /// </summary>
    public Dictionary<string, ProviderFeeRateOptions> ByPaymentMethod { get; set; } = [];

    /// <summary>
    /// The rates as the domain keeps them.
    /// </summary>
    /// <returns>The schedule.</returns>
    public ProviderFeeSchedule ToSchedule() => ProviderFeeSchedule.Create(Default.ToRate(), ByPaymentMethod.Select(x => new PaymentMethodFeeRate(x.Key, x.Value.ToRate())));

    /// <summary>
    /// What is wrong with the rates, so a bad configuration stops the start-up instead of computing wrong commissions.
    /// </summary>
    /// <returns>One text per problem; none when the rates are fine.</returns>
    public IEnumerable<string> Problems()
    {
        if (Default is null)
        {
            yield return "the Default rate is missing";
            yield break;
        }

        foreach (var problem in Default.Problems())
        {
            yield return $"Default {problem}";
        }

        foreach (var (method, rate) in ByPaymentMethod)
        {
            foreach (var problem in rate?.Problems() ?? ["is missing"])
            {
                yield return $"ByPaymentMethod:{method} {problem}";
            }
        }
    }
}

/// <summary>
/// A rate of a provider, as it is written in the configuration: basis points and minor units (rules 04 and 05).
/// </summary>
public class ProviderFeeRateOptions
{
    /// <summary>
    /// Percentage of the gross, in basis points (265 = 2.65 %).
    /// </summary>
    public int RateBasisPoints { get; set; }

    /// <summary>
    /// Fixed amount per payment, in minor units of <see cref="Currency"/>.
    /// </summary>
    public long FixedAmount { get; set; }

    /// <summary>
    /// ISO 4217 currency of <see cref="FixedAmount"/>.
    /// </summary>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// Tax on the commission, in basis points (1900 = 19 %).
    /// </summary>
    public int TaxRateBasisPoints { get; set; }

    /// <summary>
    /// The rate as the domain keeps it.
    /// </summary>
    /// <returns>The rate.</returns>
    public ProviderFeeRate ToRate() => ProviderFeeRate.Create(RateBasisPoints, Money.FromLong(FixedAmount, Currency), TaxRateBasisPoints);

    /// <summary>
    /// What is wrong with the rate.
    /// </summary>
    /// <returns>One text per problem.</returns>
    public IEnumerable<string> Problems()
    {
        if (RateBasisPoints < 0 || FixedAmount < 0 || TaxRateBasisPoints < 0)
        {
            yield return "cannot be negative";
        }

        if (string.IsNullOrWhiteSpace(Currency) || Currency.Length != 3)
        {
            yield return "needs the ISO 4217 Currency of its FixedAmount";
        }
    }
}
