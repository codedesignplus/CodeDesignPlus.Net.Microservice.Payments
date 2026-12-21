namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

/// <summary>
/// The keys Wompi declares for its credentials: the ones the tenant sends and the account keeps.
/// </summary>
public static class WompiCredentialKeys
{
    /// <summary>
    /// The public key of the merchant (<c>pub_test_</c> or <c>pub_prod_</c>).
    /// </summary>
    public const string PublicKey = "publicKey";

    /// <summary>
    /// The private key of the merchant (<c>prv_test_</c> or <c>prv_prod_</c>).
    /// </summary>
    public const string PrivateKey = "privateKey";

    /// <summary>
    /// The secret Wompi signs the collection events with (<c>test_events_</c> or <c>prod_events_</c>).
    /// </summary>
    public const string EventsSecret = "eventsSecret";

    /// <summary>
    /// The secret of the integrity signature of the hosted page (<c>test_integrity_</c> or <c>prod_integrity_</c>).
    /// </summary>
    public const string IntegritySecret = "integritySecret";

    /// <summary>
    /// The «ID Usuario principal» of «Pagos a terceros».
    /// </summary>
    public const string PayoutsUserPrincipalId = "payoutsUserPrincipalId";

    /// <summary>
    /// The API key of «Pagos a terceros».
    /// </summary>
    public const string PayoutsApiKey = "payoutsApiKey";

    /// <summary>
    /// The secret Wompi signs the events of «Pagos a terceros» with.
    /// </summary>
    public const string PayoutsEventsSecret = "payoutsEventsSecret";
}
