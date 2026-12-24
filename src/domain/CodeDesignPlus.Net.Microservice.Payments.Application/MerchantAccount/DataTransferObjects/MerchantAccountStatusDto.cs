using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

/// <summary>
/// Where the collection account of a tenant stands, for whoever has to follow it without administering it: the gateway, the
/// merchant, the status and the rates, and the same of the payouts. It carries no credential at all, not even the value of a
/// public key or the last characters of a secret, nor the URLs of the gateway's events: those are in the account itself,
/// for whoever connects it.
/// </summary>
public class MerchantAccountStatusDto
{
    /// <summary>
    /// The code of the gateway the account is connected to. <c>null</c> while it is not connected.
    /// </summary>
    /// <example>Wompi</example>
    public string? Provider { get; set; }

    /// <summary>
    /// The name the gateway has for the merchant.
    /// </summary>
    /// <example>CONJUNTO RESIDENCIAL LOS ALMENDROS PH</example>
    public string? MerchantName { get; set; }

    /// <summary>
    /// The environment of the gateway the connected credentials belong to: <c>Sandbox</c> (1) or <c>Production</c> (2).
    /// <c>null</c> while it is not connected.
    /// </summary>
    public MerchantAccountEnvironment? Environment { get; set; }

    /// <summary>
    /// Where the connection stands.
    /// </summary>
    public MerchantAccountStatus Status { get; set; }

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
    /// The rates the gateway charges for each collected payment: the tenant's own or, without them, the ones of the catalog
    /// of its gateway in its country. Rates in basis points and the fixed amount in minor units.
    /// </summary>
    public ProviderFeeScheduleDto? FeeSchedule { get; set; }

    /// <summary>
    /// Whether the rates are the ones of the catalog because the tenant has not set its own.
    /// </summary>
    /// <example>true</example>
    public bool FeeScheduleIsDefault { get; set; }

    /// <summary>
    /// The smallest payment that is collected online, one per currency in minor units; empty when there is none.
    /// </summary>
    public List<Money> MinimumAmounts { get; set; } = [];

    /// <summary>
    /// Whether the account can pay out to third parties.
    /// </summary>
    /// <example>false</example>
    public bool PayoutsEnabled { get; set; }

    /// <summary>
    /// The account at the gateway the payouts are paid from, without its whole number. <c>null</c> while payouts are not
    /// connected.
    /// </summary>
    public PayoutsSourceAccountStatusDto? PayoutsSourceAccount { get; set; }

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
    /// Takes from the view of an account only what tells where it stands.
    /// </summary>
    /// <param name="account">The view of the account.</param>
    /// <returns>The status, without credentials nor URLs.</returns>
    public static MerchantAccountStatusDto From(MerchantAccountDto account)
    {
        ArgumentNullException.ThrowIfNull(account);

        return new MerchantAccountStatusDto
        {
            Provider = account.Provider,
            MerchantName = account.MerchantName,
            Environment = account.Environment,
            Status = account.Status,
            LastValidatedAt = account.LastValidatedAt,
            InvalidReasonCode = account.InvalidReasonCode,
            InvalidReasonMessage = account.InvalidReasonMessage,
            FeeSchedule = account.FeeSchedule,
            FeeScheduleIsDefault = account.FeeScheduleIsDefault,
            MinimumAmounts = [.. account.MinimumAmounts],
            PayoutsEnabled = account.PayoutsEnabled,
            PayoutsSourceAccount = PayoutsSourceAccountStatusDto.From(account.PayoutsSourceAccount),
            PayoutFees = [.. account.PayoutFees],
            PayoutMinimumAmounts = [.. account.PayoutMinimumAmounts]
        };
    }
}

/// <summary>
/// The account at the gateway the payouts are paid from, as the status shows it: what it is, never its id at the gateway nor
/// its whole number.
/// </summary>
public class PayoutsSourceAccountStatusDto
{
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
    /// The status view of a source account.
    /// </summary>
    /// <param name="source">The view of the source account, or null.</param>
    /// <returns>The status view, or null.</returns>
    public static PayoutsSourceAccountStatusDto? From(PayoutsSourceAccountDto? source) => source is null ? null : new()
    {
        Kind = source.Kind,
        AccountType = source.AccountType,
        BankName = source.BankName,
        MaskedNumber = source.MaskedNumber
    };
}
