using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Domain;

/// <summary>
/// The collection account a tenant connects with its payment provider: the provider's merchant is the tenant's own,
/// and this service only keeps what it needs to charge and pay on its behalf.
/// </summary>
/// <remarks>
/// The credentials are the ones the gateway declares (pendings/660, block 1): a group to collect and, apart, a group to pay
/// third parties. The secret ones are never stored in clear: the aggregate keeps only their ciphertext from the Vault's
/// Transit engine, bound to the tenant, and the last four characters of each, so the tenant can tell which ones are
/// connected without the platform ever showing them again.
/// <para>
/// It is born <see cref="MerchantAccountStatus.PendingConnection"/>, without a gateway, when the tenant is created, with an
/// id derived from the tenant, so a redelivered event or a concurrent connection find the same document. The consumer that creates it
/// and the commands that connect it write the same document, hence <see cref="IVersionedAggregate"/>.
/// </para>
/// </remarks>
public class MerchantAccountAggregate(Guid id) : AggregateRootBase(id), IVersionedAggregate
{
    /// <summary>
    /// Namespace of the ids derived from the tenant. Changing it would orphan every stored account.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("6b1f3c2e-0d4a-4f7e-9c58-3a2d7e914b60");

    /// <inheritdoc/>
    public long Version { get; private set; }

    /// <summary>
    /// Tenant that owns the account.
    /// </summary>
    public Guid Tenant { get; private set; }

    /// <summary>
    /// ISO 3166-1 alpha-2 country of the tenant: the catalog of gateways offers it the ones of its country.
    /// </summary>
    public string Country { get; private set; } = null!;

    /// <summary>
    /// Code of the gateway the tenant chose when it connected the account; null while it is not connected.
    /// </summary>
    public string? Provider { get; private set; }

    /// <summary>
    /// Current state of the connection.
    /// </summary>
    public MerchantAccountStatus Status { get; private set; }

    /// <summary>
    /// Provider environment of the connected keys.
    /// </summary>
    public MerchantAccountEnvironment? Environment { get; private set; }

    /// <summary>
    /// Name the provider has for the merchant.
    /// </summary>
    public string? MerchantName { get; private set; }

    /// <summary>
    /// The collection credentials the gateway declares, the secret ones sealed by the Vault; null while the account is not
    /// connected.
    /// </summary>
    public StoredCredentials? CollectCredentials { get; private set; }

    /// <summary>
    /// The payouts credentials the gateway declares, the secret ones sealed by the Vault; null while payouts are not
    /// connected. An account can collect without paying third parties.
    /// </summary>
    public StoredCredentials? PayoutsCredentials { get; private set; }

    /// <summary>
    /// The gateway account the payouts are paid from; null while payouts are not connected.
    /// </summary>
    public PayoutsSourceAccount? PayoutsSourceAccount { get; private set; }

    /// <summary>
    /// When the keys were last validated against the provider.
    /// </summary>
    public Instant? LastValidatedAt { get; private set; }

    /// <summary>
    /// How many times in a row the provider rejected the keys since they last worked. One rejection may be transient;
    /// the account is invalidated only when they repeat.
    /// </summary>
    public int ConsecutiveRejections { get; private set; }

    /// <summary>
    /// Code of the error catalog that says why the provider stopped accepting the keys, while the account is
    /// <see cref="MerchantAccountStatus.Invalid"/>. A code and not a text, so each reader shows it in its language.
    /// </summary>
    public string? InvalidReasonCode { get; private set; }

    /// <summary>
    /// The rates the gateway charges the tenant; null while the tenant has not set them, and then the ones of the catalog of
    /// gateways for its country apply.
    /// </summary>
    public ProviderFeeSchedule? FeeSchedule { get; private set; }

    /// <summary>
    /// The smallest payment the tenant accepts online, in minor units; null while it has not set one, and then only the
    /// gateway's of the catalog applies (pendings/660).
    /// </summary>
    /// <remarks>
    /// Loose member, not a constructor argument (rule 31): accounts stored before it read it as null.
    /// </remarks>
    public Money? MinimumAmount { get; private set; }

    /// <summary>
    /// Whether the account can pay third parties.
    /// </summary>
    public bool PayoutsEnabled => Status == MerchantAccountStatus.Active && PayoutsCredentials is not null && PayoutsSourceAccount is not null;

    /// <summary>
    /// The id of the account of a tenant: always the same for the same tenant.
    /// </summary>
    /// <param name="tenant">The tenant that owns the account.</param>
    /// <returns>The deterministic id of the tenant's account.</returns>
    public static Guid IdFor(Guid tenant) => DeterministicGuid.Create(IdNamespace, tenant.ToString());

    /// <summary>
    /// Creates the account of a new tenant, waiting for its keys.
    /// </summary>
    /// <param name="tenant">The tenant that owns the account.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country of the tenant.</param>
    /// <param name="createdBy">Who created the tenant.</param>
    /// <returns>The account in <see cref="MerchantAccountStatus.PendingConnection"/>, without a gateway.</returns>
    public static MerchantAccountAggregate CreatePending(Guid tenant, string country, Guid createdBy)
    {
        DomainGuard.GuidIsEmpty(tenant, Errors.MerchantAccountTenantCannotBeEmpty);
        DomainGuard.IsNullOrEmpty(country, Errors.CountryCannotBeNullOrEmpty);

        var id = IdFor(tenant);

        var aggregate = new MerchantAccountAggregate(id)
        {
            Tenant = tenant,
            Country = country,
            Status = MerchantAccountStatus.PendingConnection,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        aggregate.AddEvent(MerchantAccountCreatedDomainEvent.Create(id, tenant, country, null));

        return aggregate;
    }

    /// <summary>
    /// Connects collection credentials already validated against the gateway the tenant chose to an account that had none.
    /// </summary>
    /// <param name="connection">The gateway and what is kept of the validated credentials.</param>
    /// <param name="updatedBy">Who connected the account.</param>
    public void Connect(MerchantConnection connection, Guid updatedBy)
    {
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.PendingConnection or MerchantAccountStatus.Disabled), Errors.MerchantAccountIsAlreadyConnected);

        DomainGuard.IsNull(connection, Errors.MerchantConnectionCannotBeNull);
        DomainGuard.IsNullOrEmpty(connection.Provider, Errors.PaymentProviderIsRequired);

        Provider = connection.Provider;
        PayoutsCredentials = null;
        PayoutsSourceAccount = null;

        Apply(connection, updatedBy);

        AddEvent(MerchantAccountConnectedDomainEvent.Create(Id, Tenant, Provider, connection.Environment, PayoutsEnabled));
    }

    /// <summary>
    /// Replaces the collection credentials of a connected account, after the tenant rotated them on the gateway's panel. The
    /// gateway does not change, and the payouts stay connected.
    /// </summary>
    /// <param name="connection">What is kept of the validated credentials.</param>
    /// <param name="updatedBy">Who replaced the keys.</param>
    public void ReplaceKeys(MerchantConnection connection, Guid updatedBy)
    {
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Errors.MerchantAccountIsNotConnected);
        DomainGuard.IsNull(connection, Errors.MerchantConnectionCannotBeNull);
        DomainGuard.IsTrue(!string.Equals(connection.Provider, Provider, StringComparison.OrdinalIgnoreCase), Errors.MerchantAccountGatewayCannotChange);

        Apply(connection, updatedBy);

        AddEvent(MerchantAccountKeysReplacedDomainEvent.Create(Id, Tenant, Provider!, connection.Environment, PayoutsEnabled));
    }

    /// <summary>
    /// Disconnects the account, payouts included, and forgets its gateway and the ciphertext of its secrets.
    /// </summary>
    /// <param name="updatedBy">Who disconnected the account.</param>
    public void Disconnect(Guid updatedBy)
    {
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Errors.MerchantAccountIsNotConnected);

        Status = MerchantAccountStatus.Disabled;
        InvalidReasonCode = null;
        ConsecutiveRejections = 0;
        Provider = null;
        Environment = null;
        MerchantName = null;
        CollectCredentials = null;
        PayoutsCredentials = null;
        PayoutsSourceAccount = null;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(MerchantAccountDisconnectedDomainEvent.Create(Id, Tenant));
    }

    /// <summary>
    /// Counts a rejection of the keys by the provider and invalidates the account when they repeat.
    /// </summary>
    /// <param name="reasonCode">Code of the error catalog that says what the provider rejected.</param>
    /// <param name="threshold">How many rejections in a row invalidate the account.</param>
    /// <returns>Whether the account changed and must be saved.</returns>
    public bool RegisterRejection(string reasonCode, int threshold)
    {
        DomainGuard.IsNullOrEmpty(reasonCode, Errors.FailureReasonIsRequired);

        if (Status != MerchantAccountStatus.Active)
        {
            return false;
        }

        ConsecutiveRejections++;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        if (ConsecutiveRejections >= threshold)
        {
            Invalidate(reasonCode, null);
        }

        return true;
    }

    /// <summary>
    /// The provider accepted the keys again: earlier rejections were transient.
    /// </summary>
    /// <returns>Whether the account changed and must be saved.</returns>
    public bool RegisterAcceptance()
    {
        if (ConsecutiveRejections == 0)
        {
            return false;
        }

        ConsecutiveRejections = 0;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        return true;
    }

    /// <summary>
    /// The provider no longer accepts the keys: the tenant stops charging online until it replaces them.
    /// </summary>
    /// <param name="reasonCode">Code of the error catalog that says what the provider rejected.</param>
    /// <param name="updatedBy">Who checked the keys, or null when the platform noticed it by itself.</param>
    public void Invalidate(string reasonCode, Guid? updatedBy)
    {
        DomainGuard.IsNullOrEmpty(reasonCode, Errors.FailureReasonIsRequired);
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Errors.MerchantAccountIsNotConnected);

        var wasActive = Status == MerchantAccountStatus.Active;

        Status = MerchantAccountStatus.Invalid;
        InvalidReasonCode = reasonCode;
        ConsecutiveRejections = 0;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        if (wasActive)
        {
            AddEvent(MerchantAccountInvalidatedDomainEvent.Create(Id, Tenant, Provider!, reasonCode));
        }
    }

    /// <summary>
    /// The stored keys were checked again against the provider and work.
    /// </summary>
    /// <param name="updatedBy">Who checked them.</param>
    public void ConfirmKeys(Guid updatedBy)
    {
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Errors.MerchantAccountIsNotConnected);

        var wasInvalid = Status == MerchantAccountStatus.Invalid;
        var now = SystemClock.Instance.GetCurrentInstant();

        Status = MerchantAccountStatus.Active;
        InvalidReasonCode = null;
        ConsecutiveRejections = 0;
        LastValidatedAt = now;
        UpdatedBy = updatedBy;
        UpdatedAt = now;

        if (wasInvalid)
        {
            AddEvent(MerchantAccountRevalidatedDomainEvent.Create(Id, Tenant, Provider!));
        }
    }

    /// <summary>
    /// Sets the rates the provider charges the tenant, as its contract with the provider says. Applies to the payments
    /// that succeed from now on; the ones already closed keep the commission they were published with.
    /// </summary>
    /// <param name="schedule">The rates.</param>
    /// <param name="updatedBy">Who set them.</param>
    public void SetFeeSchedule(ProviderFeeSchedule schedule, Guid updatedBy)
    {
        DomainGuard.IsNull(schedule, Errors.ProviderFeeScheduleIsRequired);

        FeeSchedule = schedule;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(MerchantAccountFeeScheduleChangedDomainEvent.Create(Id, Tenant, schedule));
    }

    /// <summary>
    /// Sets the smallest payment the tenant accepts online, or clears it with null (pendings/660). It can raise the
    /// provider's minimum, never lower it: the provider's page refuses a smaller payment before creating any transaction.
    /// </summary>
    /// <param name="minimum">The minimum in minor units, or null to keep only the provider's.</param>
    /// <param name="providerMinimum">The provider's minimum in the same currency, or null when it has none.</param>
    /// <param name="updatedBy">Who set it.</param>
    /// <returns><c>false</c> when the account already had that minimum and nothing changed.</returns>
    public bool SetMinimumAmount(Money? minimum, Money? providerMinimum, Guid updatedBy)
    {
        DomainGuard.IsTrue(minimum is not null && minimum.Amount <= 0, Errors.MinimumAmountMustBePositive);
        DomainGuard.IsTrue(minimum is not null && providerMinimum is not null && minimum.Currency == providerMinimum.Currency && minimum.Amount < providerMinimum.Amount, Errors.MinimumAmountBelowProviderMinimum);

        if (MinimumAmount == minimum)
        {
            return false;
        }

        MinimumAmount = minimum;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(MerchantAccountMinimumAmountChangedDomainEvent.Create(Id, Tenant, minimum));

        return true;
    }

    /// <summary>
    /// Connects the payouts of a connected account, with credentials already validated against its gateway in the
    /// environment of the account. Connecting them again replaces the ones there were.
    /// </summary>
    /// <param name="connection">What is kept of the payouts credentials and the account the payouts are paid from.</param>
    /// <param name="updatedBy">Who connected them.</param>
    public void ConnectPayouts(PayoutsConnection connection, Guid updatedBy)
    {
        DomainGuard.IsTrue(Status is not (MerchantAccountStatus.Active or MerchantAccountStatus.Invalid), Errors.MerchantAccountIsNotConnected);
        DomainGuard.IsNull(connection, Errors.MerchantConnectionCannotBeNull);
        DomainGuard.IsNull(connection.Credentials, Errors.MerchantSecretsAreRequired);
        DomainGuard.IsTrue(connection.SourceAccount is null || string.IsNullOrWhiteSpace(connection.SourceAccount.Id), Errors.PayoutsSourceAccountIsRequired);

        PayoutsCredentials = connection.Credentials;
        PayoutsSourceAccount = connection.SourceAccount;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(MerchantAccountPayoutsConnectedDomainEvent.Create(Id, Tenant, Provider!, connection.SourceAccount.Id));
    }

    /// <summary>
    /// Disconnects the payouts and forgets the ciphertext of their credentials; the account keeps collecting.
    /// </summary>
    /// <param name="updatedBy">Who disconnected them.</param>
    public void DisconnectPayouts(Guid updatedBy)
    {
        DomainGuard.IsTrue(PayoutsCredentials is null, Errors.MerchantAccountPayoutsAreNotConnected);

        PayoutsCredentials = null;
        PayoutsSourceAccount = null;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(MerchantAccountPayoutsDisconnectedDomainEvent.Create(Id, Tenant));
    }

    /// <summary>
    /// Describes the account as it is now, for the copy that asks for it. It does not change it.
    /// </summary>
    /// <returns>The snapshot, without credentials.</returns>
    public MerchantAccountSnapshotDomainEvent TakeSnapshot() => new(Id, Tenant, Provider, Status, PayoutsCredentials is not null && PayoutsSourceAccount is not null);

    private void Apply(MerchantConnection connection, Guid updatedBy)
    {
        DomainGuard.IsNull(connection.Credentials, Errors.MerchantSecretsAreRequired);

        var now = SystemClock.Instance.GetCurrentInstant();

        Status = MerchantAccountStatus.Active;
        InvalidReasonCode = null;
        ConsecutiveRejections = 0;
        Environment = connection.Environment;
        MerchantName = connection.MerchantName;
        CollectCredentials = connection.Credentials;
        LastValidatedAt = now;
        UpdatedBy = updatedBy;
        UpdatedAt = now;
    }
}
