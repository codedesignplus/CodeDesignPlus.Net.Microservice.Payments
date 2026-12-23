using System.ComponentModel.DataAnnotations;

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
    /// Page the provider returns to when the caller of a payment does not send one.
    /// </summary>
    [Required]
    public Uri DefaultReturnUrl { get; set; } = null!;

    /// <summary>
    /// Where the webhooks of the gateways start: the collection events of a gateway arrive at
    /// <c>{EventsBaseUrl}{gateway}</c> and its payouts events at <c>{EventsBaseUrl}{gateway}/payouts</c>. The same for every
    /// tenant; each merchant configures them on its gateway's panel.
    /// </summary>
    [Required]
    public Uri EventsBaseUrl { get; set; } = null!;

    /// <summary>
    /// The URL a merchant configures on its gateway's panel for the collection events.
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <returns>The URL, or null when there is no gateway.</returns>
    public string? EventsUrlOf(string? gateway) => string.IsNullOrWhiteSpace(gateway) ? null : $"{EventsBaseUrl.ToString().TrimEnd('/')}/{gateway.Trim().ToLowerInvariant()}";

    /// <summary>
    /// The URL a merchant configures on its gateway's panel for the payouts events: apart from the collection one, because
    /// a gateway may use the same event name in both products with different bodies (Wompi's <c>transaction.updated</c>).
    /// </summary>
    /// <param name="gateway">Code of the gateway.</param>
    /// <returns>The URL, or null when there is no gateway.</returns>
    public string? PayoutsEventsUrlOf(string? gateway) => EventsUrlOf(gateway) is { } url ? $"{url}/payouts" : null;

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
    /// How long the list of banks a gateway pays to is kept in the cache: it is the same for every tenant of an
    /// environment and changes seldom, and it is read on every quote, payout and view of a beneficiary (pendings/809).
    /// </summary>
    public TimeSpan PayoutBanksCacheLifetime { get; set; } = TimeSpan.FromHours(6);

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

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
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

        if (PayoutBanksCacheLifetime <= TimeSpan.Zero)
        {
            yield return new ValidationResult("PayoutBanksCacheLifetime must be greater than zero.", [nameof(PayoutBanksCacheLifetime)]);
        }

        if (InvalidateAfterRejections <= 0)
        {
            yield return new ValidationResult("InvalidateAfterRejections must be greater than zero.", [nameof(InvalidateAfterRejections)]);
        }

        if (ReconciliationBatchSize <= 0)
        {
            yield return new ValidationResult("ReconciliationBatchSize must be greater than zero.", [nameof(ReconciliationBatchSize)]);
        }
    }
}
